# Tasks

## 1. Domain Entities & EF Core Migrations

- [x] 1.1 Add `IsMatchTrackingEnabled` and `RecentMatchWindow` properties to `HoyolabAccount`, create `TrackedMatch` and `MatchTrackingDestination` entities under `src/GitcgNetCord.MainApp/Entities/`, and configure `AppDbContext` mappings (`jsonb` conversions with `ValueComparer`, foreign keys, and query indexes) and verify `dotnet build src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj` compiles cleanly.
- [x] 1.2 Generate and apply the EF Core schema migration via CLI (`dotnet ef migrations add AddTcgMatchTracking --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` and `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`) after stopping `main` if Aspire is active (`aspire resource main stop`), and verify the new tables/columns appear in `gitcgnetcord` via `dbx_describe_table` and `__EFMigrationsHistory`.

## 2. Configuration & Aspire / Service Wiring

- [x] 2.1 Add `MatchTrackingOptions` (`PollingIntervalMinutes = 5`, `AccountThrottleMs = 1500`, `WhitelistedMatchTypes = ["Matching Mode", "Arena of Champions", "Teammate Invitation"]`) under `src/GitcgNetCord.MainApp/Configuration/` and default section in `appsettings.json`, verifying `AddOptionsWithValidateOnStart<MatchTrackingOptions>()` passes startup validation.
- [x] 2.2 Verify existing Aspire AppHost resource wiring (`gitcgnetcorddb` and `redis` in `src/AppHost/AppHost.cs`) and register all match-tracking services, repositories, and `MatchTrackingWorker` in `src/GitcgNetCord.MainApp/Extensions/Extensions.cs`, confirming the solution builds with `dotnet build GitcgNetCord.slnx --no-restore`.

## 3. HoYoLAB `gcg/matchList` Client & Core Tracking Logic

- [x] 3.1 Add `Responses/GcgMatchList/Data.cs` and `Response.cs`, implement `GetGcgMatchListAsync` (`event/game_record/genshin/api/gcg/matchList`) in `src/HoyolabHttpClient/HoyolabHttpClientService.cs`, add `HoyolabGcgMatchListService`, and write unit tests verifying JSON deserialization of `recent_matches` and `favourite_matches` (including `Arena of Champions`, `Matching Mode`, `Teammate Invitation`, `Duel`, and `Heated Battle Mode`).
- [x] 3.2 Implement `MatchWindowDetector` (composite match signature and ordered tail-to-prefix sliding-window diff without relying on `game_id`) and `MatchTypeWhitelistFilter`, plus xUnit tests covering reused `game_id`, same-minute consecutive identical matches, silent baseline seeding, and whitelist/non-whitelist classification.
- [x] 3.3 Implement `TrackedMatchService` (persistence, `IconSmall` → `CardRole` ID mapping with fallback, toggle `IsStatsIncluded`, stats aggregation, history query, and `HoyolabAccountService` removal/re-link cleanup) and `MatchTrackingDestinationService` (DM & thread subscription CRUD with permission/ownership checks), verified by EF Core InMemory xUnit tests.
- [x] 3.4 Implement `MatchNotificationDeliveryService` (English embed builder reusing role emojis from `HybridCache`, `[Exclude from Stats]`/`[Restore to Stats]` button on whitelisted matches only, and auto-disable on HTTP 403/404), `MatchTrackingProcessor`, and `MatchTrackingWorker`, verified by unit tests covering error isolation, chronological delivery order, and 403/404 destination disabling.

## 4. NetCord Slash Commands & Component Interactions

- [x] 4.1 Implement `/tcg-track` slash command handlers (`enable`, `disable`, `subscribe`, `unsubscribe`, `destinations`, `stats`, `history`) in `src/GitcgNetCord.MainApp/Commands/Slash/TcgTrackSlashCommand.cs` with all user-facing text in English, DM fallback warnings, thread owner / approved parent channel enforcement, and invariant win-rate formatting (`0.0%` / `0.00%`).
- [x] 4.2 Implement `TcgTrackToggleComponentInteraction` (`ttrk-toggle:{matchId}`) enforcing owner-only permission (`DiscordUserId`) and updating the message embed and button in place, and register the `/tcg-track` command group and button handler in `src/GitcgNetCord.MainApp/Modules/Feats/HoyolabGcgModule.cs` without altering `/tcg`.
- [x] 4.3 Add xUnit tests covering `/tcg-track` command flows, thread ownership/unapproved channel rejections, stats/history filtering (`IsStatsIncluded`), and owner vs non-owner button toggle authorization.

## 5. Verification & Integration Checks

- [x] 5.1 Run the scoped test suite (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`) and verify all existing and newly added xUnit tests pass with zero failures.
- [x] 5.2 Run full solution release verification (`dotnet build GitcgNetCord.slnx --configuration Release --no-restore` and `dotnet test GitcgNetCord.slnx --configuration Release --no-build`) and restart `main` via `aspire resource main start` if Aspire was stopped.
