# Tasks

## 1. Entity Schema & EF Core Migration

- [x] 1.1 Update `TrackedMatch`, `HoyolabAccount`, and `AppDbContext` to replace `HoyolabAccountId`/`DiscordUserId` with `GameUid` and `Region` and index `TrackedMatches` by `GameUid` (verified via `dotnet ef migrations has-pending-model-changes --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`).
- [x] 1.2 Generate EF Core migration `UseGameUidForTrackedMatches` via `dotnet ef migrations add UseGameUidForTrackedMatches --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`, adding SQL backfill from `HoyolabAccounts` (`GameRoleId`, `Region`) and orphan cleanup before dropping legacy columns/FKs (verified via generated migration file and `has-pending-model-changes`).
- [x] 1.3 Apply the migration to the target PostgreSQL database via `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` (verified via `dotnet ef migrations list`).

## 2. Core Match Tracking & Query Services

- [x] 2.1 Update `TrackedMatchService` (`RecordMatchAsync`, `ToggleStatsInclusionAsync`, `GetStatsAsync`, `GetRecentHistoryAsync`) to key records by `GameUid`, deduplicate across concurrent Discord trackers using `occurrenceIndex`, and authorize toggles via active `HoyolabAccounts` links matching `GameUid`, with unit tests in `TrackedMatchAndDestinationTests.cs` passing.
- [x] 2.2 Update `MatchTrackingProcessor` to pass per-replay `occurrenceIndex` from `RecentMatches` to `RecordMatchAsync`, with processor deduplication and consecutive-identical-match tests in `MatchTrackingProcessorAndDeliveryTests.cs` passing.

## 3. NetCord Handlers, Autocomplete & Dashboard

- [x] 3.1 Update `TcgTrackToggleComponentInteraction` to render updated match embeds directly from `TrackedMatch.GameUid` and `TrackedMatch.Region` without querying `HoyolabAccounts`.
- [x] 3.2 Update `TcgTrackSlashCommand`, `DashboardComponentInteraction`, `UserDashboardService`, and `MatchTypeAutocompleteProvider` to query `TrackedMatches` by `GameUid` (`GameRoleId`), with `UserDashboardServiceTests.cs`, `MatchTrackerServiceTests.cs`, and `TcgTrackCommandsTests.cs` passing.

## 4. Verification

- [x] 4.1 Run full Release build and xUnit test verification (`dotnet build GitcgNetCord.slnx --configuration Release --no-restore` and `dotnet test GitcgNetCord.slnx --configuration Release --no-build`) and confirm all tests pass (`GitcgNetCord.MainApp.Tests`: 225/225, `GitcgSkia.Tests`: 19/19).

## Workflow follow-up

- Archive this change with `/openspec-archive-change`.
