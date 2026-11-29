# Tasks

## 1. EF Core Schema & Migration

- [x] 1.1 Add `public DateOnly? LastDailyCheckDate { get; set; }` to `HoyolabAccount` (`src/GitcgNetCord.MainApp/Entities/HoyolabAccount.cs`) and verify `dotnet build src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj` compiles cleanly
- [x] 1.2 Generate the EF Core migration with `dotnet ef migrations add AddLastDailyCheckDateToHoyolabAccount --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` and verify the generated migration adds only the nullable `LastDailyCheckDate` column to `HoyolabAccounts`
- [x] 1.3 Apply the migration to the database with `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` and verify schema via `dbx_describe_table` / `__EFMigrationsHistory`

## 2. Snapshot Deduplication & Check Tracking

- [x] 2.1 Add a read-only `GetLatestSnapshotAsync(Guid hoyolabAccountId, CancellationToken cancellationToken = default)` method (using `.AsNoTracking()`) to `CardSnapshotService` (`src/GitcgNetCord.MainApp/Entities/Repositories/CardSnapshotService.cs`) ordered by `CreatedAt` descending, and verify with unit tests in `tests/GitcgNetCord.MainApp.Tests/DailySnapshotProcessorTests.cs`
- [x] 2.2 Update `DailySnapshotProcessor.ProcessSnapshotsAsync` (`src/GitcgNetCord.MainApp/Infrastructure/DailySnapshotProcessor.cs`) to: (a) skip processing when `!request.ForceUpdate` and either `account.LastDailyCheckDate == DateOnly.FromDateTime(localGameDate)` or `daily-yyyyMMdd` already exists; (b) persist `daily-yyyyMMdd` only when `existing != null` (under `ForceUpdate`) or `latestSnapshot == null` or `totalGames != latestSnapshot.TotalGames`; (c) build an unsaved transient `CardSnapshot` (`Id = Guid.Empty`, `Name = snapshotName`, `CreatedAt = nowUtc`) for delivery when persistence is skipped; and (d) persist `account.LastDailyCheckDate = DateOnly.FromDateTime(localGameDate)` after HoYoLAB fetch succeeds
- [x] 2.3 Add xUnit tests in `tests/GitcgNetCord.MainApp.Tests/DailySnapshotProcessorTests.cs` covering: baseline save on first run, skipping snapshot creation when `TotalGames` is unchanged while updating `LastDailyCheckDate`, skipping repeat worker ticks on the same server date, persisting a new snapshot when `TotalGames` increases after idle days, and `ForceUpdate` behavior

## 3. Daily Report Delivery Notice & End-to-End Test Verification

- [x] 3.1 Update `DailyReportDeliveryService.BuildDailyReportEmbed` (`src/GitcgNetCord.MainApp/Infrastructure/DailyReportDeliveryService.cs`) to use `"No matches were recorded during this period."` when `result.TotalGames == 0` and `previousSnapshot != null && dayDiff > 1`, while keeping `"No matches were recorded for this server day."` when `previousSnapshot == null || dayDiff <= 1`
- [x] 3.2 Add xUnit tests in `tests/GitcgNetCord.MainApp.Tests/DailyReportDeliveryTests.cs` verifying zero-match single-day notice, zero-match multi-day period (`YYYY-MM-DD ~ YYYY-MM-DD (N days)` with `"No matches were recorded during this period."`), and transient `CardSnapshot` delivery resolving the last persisted snapshot
- [x] 3.3 Run the `GitcgNetCord.MainApp.Tests` xUnit test suite via `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` (using `run-tests`) and verify all tests pass with zero failures
