# Tasks

## 1. Core Emoji Target Normalization & Shared Cache Service

- [x] 1.1 Add a helper in `src/HoyolabHttpClient/HoyolabSharedUtils.cs` to normalize the truncated `"aligned"` URL and produce deduplicated `(EmojiName, IconUrl)` system icon targets, and add unit tests in `tests/GitcgNetCord.MainApp.Tests` verifying duplicate `"aligned"` URLs collapse to a single upload target while `UrlToEmojis` lookup still resolves both URLs.
- [x] 1.2 Create `ApplicationEmojiCacheService` in `src/GitcgNetCord.MainApp/Infrastructure/` (registered in `Extensions.cs`) owning `"discord:application_emojis"`, duplicate-safe dictionary building (`GroupBy(x => x.Name)`), and `InvalidateAsync()` (evicting both `"discord:application_emojis"` and `"card-roles:en-us"` via `HoyolabCardRoleService`), refactor `DiscordMatchNotificationSender` and `DailyReportDeliveryService` to use it, and verify unit tests in `MatchTrackingProcessorAndDeliveryTests` / `DailyReportDeliveryTests` confirm cache invalidation and duplicate-key safety pass.

## 2. Hardening `/update-emojis` Execution & Operator Authorization

- [x] 2.1 Update `src/GitcgNetCord.MainApp/Commands/Slash/UpdateEmojisSlashCommand.cs` to merge deduplicated role and system emoji targets, throttle downloads/uploads with `SemaphoreSlim(4, 4)` while preserving `using` disposal of `SKBitmap`/`SKData`, invoke `ApplicationEmojiCacheService.InvalidateAsync()`, and format the English response via a pure `FormatUpdateEmojisSummary` helper capped safely under 2,000 characters; verify with xUnit tests covering summary truncation, zero-new-emoji output, and bounded upload deduplication.
- [x] 2.2 Extend `src/GitcgNetCord.MainApp/Commands/Preconditions/RequireDevRoleAttribute.cs` (or introduce `RequireBotOperatorAttribute`) to authorize Discord Application Owners/team members (via cached `GetCurrentApplicationAsync()`), configured `Discord:OperatorUserIds`, and `Discord:DevRoleId` (defaulting to `1236343128336629780`) in both Guilds and DMs with English denial messages, and add unit tests covering owner, dev-role, and unauthorized-user cases.

## 3. Defensive Emoji Lookups Across Bot Commands & Handlers

- [x] 3.1 Add shared safe-lookup helpers (`ToSafeEmojiDictionary` / `GetEmojiOrFallback`) and update `TcgSlashCommand.cs`, `DeckSlashCommand.cs`, `CardCodeGatewayHandler.cs`, `ReplaysGatewayHandler.cs`, `DeckEditorPlugin.cs`, and `SelectDecksComponentInteraction.cs` so missing or duplicate Discord emoji names fall back cleanly (`:question:` or omitted menu emoji) instead of throwing `KeyNotFoundException` or `ArgumentException`; verify with unit tests for missing-key and duplicate-key lookup behavior.

## 4. Operator & Self-Hosting Documentation

- [x] 4.1 Document the `/update-emojis` post-deployment and patch-update workflow (authorization, cache invalidation behavior, rate-limit safety, and why previously posted `:question:` messages are not retroactively updated) in `docs/wiki/Self-Hosting-and-Deployment.md`, `README.md`, and `CHANGELOG.md` (`[Unreleased]`), and verify all markdown links and formatting render cleanly.

## 5. Final Verification

- [x] 5.1 Run `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` and `dotnet build GitcgNetCord.slnx --configuration Release` (stopping and restarting the Aspire `main` resource if `aspire ps` shows it active) and verify all builds and xUnit tests pass with zero warnings or failures.

## Workflow follow-up

- Archive the change with `/openspec-archive-change` after implementation and verification are complete.
