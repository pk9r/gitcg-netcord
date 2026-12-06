# Design

## Context

See [proposal.md](proposal.md) for motivation and scope, and [spec.md](specs/application-emoji-management/spec.md) for observable requirements.

Relevant current architecture:
- **`UpdateEmojisSlashCommand`** (`src/GitcgNetCord.MainApp/Commands/Slash/UpdateEmojisSlashCommand.cs`) fetches existing application emojis via `client.Rest.GetApplicationEmojisAsync`, fetches character roles directly from `HoyolabHttpClientService.GetCardRolesAsync()`, combines them with `HoyolabSharedUtils.UrlToEmojis`, and invokes `Task.WhenAll` across all items without a concurrency limit.
- **Shared Emoji Cache**: Both `DiscordMatchNotificationSender` (`MatchNotificationDeliveryService.cs`) and `DailyReportDeliveryService` cache the `Dictionary<string, string>` under `HybridCache` key `"discord:application_emojis"` with a 1-hour expiration, duplicating cache logic and failing to deduplicate duplicate emoji names returned by Discord.
- **Card Role Cache**: `HoyolabCardRoleService` caches HoYoLAB card roles under `HybridCache` key `"card-roles:{lang}"` (default `en-us`). `MatchTrackingProcessor` uses this map to convert match lineup icon URLs to `CardId` values persisted in `TrackedMatches`.
- **Direct Emoji Indexing**: `TcgSlashCommand`, `DeckSlashCommand`, `CardCodeGatewayHandler`, `ReplaysGatewayHandler`, `DeckEditorPlugin`, and `SelectDecksComponentInteraction` call `GetApplicationEmojisAsync` directly and build dictionaries with `ToImmutableDictionary(x => x.Name)` followed by `emojis[id]` indexing.
- **Duplicate Source Name**: `HoyolabSharedUtils.UrlToEmojis` maps two URLs (a truncated base URL and the full icon URL) to `"aligned"`, causing concurrent duplicate uploads on a clean application.
- **Authorization**: `RequireDevRoleAttribute<TContext>` currently hardcodes `GitcgvnDevRoleId = 1236343128336629780` and rejects non-guild contexts.

## Goals / Non-Goals

**Goals:**
- Invalidate `"discord:application_emojis"` and card-role caches immediately upon completing `/update-emojis`.
- Eliminate Discord global rate-limit bursts and HoYoLAB CDN spikes during `/update-emojis` via bounded concurrency.
- Prevent duplicate `"aligned"` emoji creation and harden all dictionary builders against pre-existing duplicate emoji names on Discord.
- Keep `/update-emojis` completion messages safely within Discord's 2,000-character limit and guard all emoji consumers against missing keys.
- Authorize Discord Application Owners (and configurable operator IDs/roles) alongside the existing dev role so self-hosters can run `/update-emojis` out of the box, and document it in deployment guides.

**Non-Goals:**
- Retroactively editing previously posted Discord messages that contain literal `:question:` text.
- Backfilling historical `TrackedMatches` database rows that recorded `CardId = 0` when HoYoLAB card-role metadata was not yet available.
- Automatic deletion/pruning of existing Discord Application Emojis or adding new Aspire AppHost / database / Redis resources.

## Decisions

### Decision 1: Centralize Application Emoji Resolution & Cache Invalidation
- **Choice**: Extract a shared `ApplicationEmojiCacheService` (or `IApplicationEmojiProvider`) in `GitcgNetCord.MainApp.Infrastructure` owning the `"discord:application_emojis"` cache key, duplicate-safe dictionary construction (`GroupBy(x => x.Name)` taking first entry), and `InvalidateAsync()` (which removes `"discord:application_emojis"` and triggers card-role cache eviction for `"en-us"` in `HoyolabCardRoleService`). Inject this service into `DiscordMatchNotificationSender`, `DailyReportDeliveryService`, and `UpdateEmojisSlashCommand`.
- **Rationale**: Eliminates duplicated `HybridCache` logic between match notifications and daily reports, ensures `UpdateEmojisSlashCommand` always clears the exact same cache key, and guarantees duplicate emoji names already on Discord never throw `ArgumentException`.
- **Alternative Considered**: Calling `HybridCache.RemoveAsync("discord:application_emojis")` directly from `UpdateEmojisSlashCommand` while duplicating string constants across three files (rejected because cache key drift and duplicated `ToDictionary` logic remain fragile).

### Decision 2: Bounded Concurrency (`SemaphoreSlim`) and Pre-Upload Deduplication
- **Choice**: Build a deduplicated list of `(EmojiName, IconUrl)` upload targets (normalized via a helper in `HoyolabSharedUtils` or `UpdateEmojisSlashCommand` so the truncated `"aligned"` URL resolves to the full URL and deduplicates by `EmojiName` before creating tasks), filter against existing Discord emojis, and gate `LoadHttpImageAsync` + `EncodeThenUploadAsync` through a `SemaphoreSlim(4, 4)`.
- **Rationale**: NetCord's `RestClient` already includes `RateLimitManager` with `RateLimitHandling.Retry`, so a small concurrency cap of `4` prevents 100+ cold requests from hitting Discord's 50 req/s global rate limit or overloading HoYoLAB CDN before the first `X-RateLimit-Bucket` header arrives, while completing ~130 cold uploads well within Discord's 15-minute deferred interaction window.
- **Alternative Considered**: Strictly sequential loop (`SemaphoreSlim(1, 1)`) (unnecessarily slow for cold setup) or unbounded `Task.WhenAll` (current bug causing cold bursts and duplicate `"aligned"` race conditions).

### Decision 3: Deterministic SkiaSharp Disposal & 2,000-Char Response Truncation
- **Choice**: Keep `using var icon` (`SKBitmap`) and `using var encoded` (`SKData`) scoped per upload worker so native memory is released immediately after each image upload. Extract a pure helper `FormatUpdateEmojisSummary(IReadOnlyList<string> createdEmojiMentions, int maxLength = 2000)` that returns `"Emojis are already up to date (0 new emojis created)."` when empty, or `"Emojis updated! Created {count} new emoji(s):\n..."` while appending mentions only up to `maxLength` with a `"... and {remaining} more."` suffix.
- **Rationale**: Pure formatting helper is trivially unit-testable in xUnit and eliminates `400 Bad Request` failures on initial setup runs.

### Decision 4: Defensive Emoji Lookup Across Direct Consumers
- **Choice**: Add a small shared extension/helper (e.g., `ToSafeEmojiDictionary` + `GetEmojiDisplayOrFallback(id, fallback = ":question:")`) and apply it in `TcgSlashCommand`, `DeckSlashCommand`, `CardCodeGatewayHandler`, `ReplaysGatewayHandler`, `DeckEditorPlugin`, and `SelectDecksComponentInteraction`. For `StringMenuSelectOptionProperties` in `DeckSlashCommand.GetDeckListAsync`, only call `.WithEmoji(...)` when the emoji exists.
- **Rationale**: Prevents unhandled `KeyNotFoundException` or `ArgumentException` crashes across user commands if an emoji has not been synced yet or if duplicate emoji names exist on Discord.

### Decision 5: Operator Authorization Beyond Hardcoded Role ID
- **Choice**: Update `RequireDevRoleAttribute` (or rename/extend as `RequireBotOperatorAttribute`) to check:
  1. Optional `Discord:OperatorUserIds` (`ulong[]`) or `Discord:DevRoleId` (`ulong`, defaulting to `1236343128336629780` for backward compatibility).
  2. Discord Application Owner / Team Owner check via `GatewayClient.Rest.GetCurrentApplicationAsync()` (caching the owner/team IDs in memory so repeated checks do not hit Discord REST). Allow execution in both Guilds and DMs when the caller is an authorized application owner/operator.
- **Rationale**: Self-hosters running `ghcr.io/pk9r/gitcg-netcord` cannot possess the hardcoded GITCGVN role ID `1236343128336629780`. Checking the Discord Application Owner dynamically requires zero extra configuration for self-hosters while preserving the existing dev role workflow in GITCGVN.
- **Alternative Considered**: Requiring manual `Discord__DevRoleId` configuration for every self-hoster (adds friction and still fails if they forget to set it before first `/update-emojis` run).

### Decision 6: Operator & Self-Hosting Documentation
- **Choice**: Add an "Initial Emoji Sync & Patch Updates (`/update-emojis`)" subsection to `docs/wiki/Self-Hosting-and-Deployment.md`, reference it in `README.md`, and record changes in `CHANGELOG.md`. Explicitly explain:
  - When to run `/update-emojis` (after initial bot startup and after new Genshin Impact TCG character patches).
  - Who is authorized (bot application owner / configured dev role).
  - Cache invalidation behavior and why previously posted Discord messages showing `:question:` are not retroactively edited.
- **Rationale**: Aligns with the existing separation between player-facing guides (`docs/wiki/` bilingual pages) and English-only operator/deployment docs (`Self-Hosting-and-Deployment.md`).

## Risks / Trade-offs

- **[Transient failure calling `GetCurrentApplicationAsync()` during precondition check]** → Mitigation: Cache application owner/team IDs after first successful lookup, and on transient REST errors fall back to configured `OperatorUserIds` / `DevRoleId` with a logged warning.
- **[Historical `TrackedMatches` stored with `CardId = 0` before card-role metadata existed]** → Mitigation: Document clearly that `/update-emojis` fixes future notifications and matches recorded with valid `CardId > 0`; existing `CardId = 0` rows remain `:question:`.
- **[Discord 2,000 Application Emoji limit]** → Mitigation: Out of scope to auto-delete emojis; surface Discord REST errors clearly in command response/logs if the cap is reached.
