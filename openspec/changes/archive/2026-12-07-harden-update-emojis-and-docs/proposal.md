# Proposal

## Why

Running `/update-emojis` after new Genshin Impact Genius Invokation TCG characters are released does not immediately fix `(:question:)` placeholders in newly sent match-tracking notifications, `/tcg-track` views, or daily reports because `MatchNotificationDeliveryService` and `DailyReportDeliveryService` cache application emojis in `HybridCache` (`discord:application_emojis`) for 1 hour without invalidation. In addition, `/update-emojis` fires all missing HoYoLAB image downloads and Discord `CreateApplicationEmojiAsync` requests concurrently via unbounded `Task.WhenAll`, risking Discord rate limits on cold runs, duplicate `"aligned"` emoji creation, and >2,000-character response failures, while operator and self-hosting documentation does not mention running `/update-emojis` at all.

## What Changes

- **Cache invalidation on emoji sync**: Evict/refresh the shared Discord application emoji cache (`discord:application_emojis`) and HoYoLAB card-role metadata cache (`card-roles:en-us` / configured languages) upon completing `/update-emojis`, so subsequent match notifications, `/tcg-track` commands, and daily reports resolve newly uploaded characters immediately (noting that previously posted Discord messages with literal `:question:` text or DB rows recorded with `CardId = 0` are not retroactively rewritten).
- **Rate-limit & concurrency hardening for `/update-emojis`**:
  - Bound concurrent HoYoLAB image fetches and Discord `CreateApplicationEmojiAsync` uploads (for example via `SemaphoreSlim`) instead of unbounded `Task.WhenAll` bursts.
  - Deduplicate target emoji names before uploading (preventing the dual-URL `"aligned"` entry in `HoyolabSharedUtils.UrlToEmojis` from creating duplicate `"aligned"` emojis that break `ToDictionary` / `ToImmutableDictionary` lookups across commands).
  - Safely format/truncate or summarize the `/update-emojis` completion message within Discord's 2,000-character message limit when many emojis are created at once.
  - Guard against missing emoji keys (`TryGetValue` fallback instead of throwing `KeyNotFoundException`) in commands and gateway handlers that read application emojis directly.
- **Operator authorization & documentation**:
  - Review and generalize `/update-emojis` authorization beyond the hardcoded `GitcgvnDevRoleId` so self-hosters and authorized bot operators can run it in their own deployments (details to be finalized in `design.md`).
  - Document the requirement to run `/update-emojis` after initial deployment and after new Genshin Impact TCG character patches (including rate-limit/cache expectations and permission requirements) in [`docs/wiki/Self-Hosting-and-Deployment.md`](docs/wiki/Self-Hosting-and-Deployment.md) and [`README.md`](README.md).
- **Infrastructure**: No new databases, caches, or Aspire AppHost resources are required; the change reuses the existing `HybridCache` (in-memory + Redis) registration.

## Capabilities

### New Capabilities
- `application-emoji-management`: Synchronizing missing HoYoLAB TCG role and system icons to Discord Application Emojis via `/update-emojis` with bounded concurrency, duplicate-name protection, safe response formatting, shared `HybridCache` invalidation, defensive lookup fallbacks, and operator authorization/documentation.

### Modified Capabilities
<!-- None: downstream capabilities (`tcg-match-tracking`, `card-daily-thread-report`) consume the shared `discord:application_emojis` cache transparently without spec-level requirement changes. -->

## Impact

- **Application Code (`src/GitcgNetCord.MainApp`)**:
  - `Commands/Slash/UpdateEmojisSlashCommand.cs` (concurrency throttling, deduplication, `HybridCache` invalidation, response length safety)
  - `Commands/Preconditions/RequireDevRoleAttribute.cs` / `Modules/UpdateEmojisModule.cs` (operator/self-hoster access scope)
  - Emoji-consuming slash commands & handlers (`TcgSlashCommand.cs`, `DeckSlashCommand.cs`, `CardCodeGatewayHandler.cs`, `ReplaysGatewayHandler.cs`, `DeckEditorPlugin.cs`, `SelectDecksComponentInteraction.cs`) for safe missing-emoji fallback
  - `Infrastructure/MatchNotificationDeliveryService.cs` & `Infrastructure/DailyReportDeliveryService.cs` (shared cache key coordination / duplicate-key resilience)
- **Shared Client (`src/HoyolabHttpClient`)**:
  - `HoyolabSharedUtils.cs` (duplicate `"aligned"` mapping in `UrlToEmojis`)
- **Documentation**:
  - `docs/wiki/Self-Hosting-and-Deployment.md`
  - `README.md`
  - `CHANGELOG.md`
- **Tests (`tests/GitcgNetCord.MainApp.Tests`)**:
  - Unit tests covering emoji deduplication, bounded upload/cache invalidation behavior, and safe response formatting.
