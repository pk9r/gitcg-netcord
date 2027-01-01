# Tasks

## 1. Entities, DbContext & Design-Time Factory

- [x] 1.1 Create `MatchRecord` and `MatchRecordEvent` entities in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/Persistence/`
- [x] 1.2 Create `MatchRecorderDbContext` (schema `match_recorder`, `uuidv7()`, `jsonb` comparers, `ConcurrencyVersion` token, unique/card/reaction indexes) in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/Persistence/MatchRecorderDbContext.cs`
- [x] 1.3 Create `MatchRecorderDbContextFactory` configuring `MigrationsHistoryTable("__EFMigrationsHistory_MatchRecorder", "match_recorder")` in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/Persistence/MatchRecorderDbContextFactory.cs`

## 2. Options, Services & Auth

- [x] 2.1 Create `MatchRecorderOptions` (`Enabled = false`, `OperatorToken`, `DefaultGameVersion`, `MaxUploadBytes`, `MaxFailedTokenAttempts`, `TokenLockoutMinutes`) in `src/GitcgNetCord.MainApp/Configuration/MatchRecorderOptions.cs`
- [x] 2.2 Create `MatchRecordService` (CRUD, event query by card/reaction, atomic event replacement, optimistic concurrency check) in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/Persistence/MatchRecordService.cs`
- [x] 2.3 Create `IGameVersionProvider` & `GameVersionProvider` (read-only `AppDbContext.GameVersions` lookup with fallback to `MatchRecorderOptions.DefaultGameVersion`) in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/GameVersionProvider.cs`
- [x] 2.4 Create `MatchRecorderOperatorAuthService` (constant-time SHA-256 comparison, fail-closed, per-circuit state, brute-force lockout using `TimeProvider`) in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/MatchRecorderOperatorAuthService.cs`
- [x] 2.5 Wire options and conditional registration (`MatchRecorder:Enabled`) in `src/GitcgNetCord.MainApp/Extensions/Extensions.cs` and `src/GitcgNetCord.MainApp/Program.cs`

## 3. EF Core Migration

- [x] 3.1 Generate migration via `dotnet ef migrations add AddMatchRecorderSchema --context MatchRecorderDbContext --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp --output-dir Migrations/MatchRecorder`
- [x] 3.2 Verify `dotnet ef migrations has-pending-model-changes --context MatchRecorderDbContext --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` reports no pending changes and `AppDbContextModelSnapshot.cs` is untouched

## 4. Tests & Verification

- [x] 4.1 Add `MatchRecorderOperatorAuthServiceTests` (fail-closed, circuit isolation, lock/unlock, lockout + recovery with fake `TimeProvider`) in `tests/GitcgNetCord.MainApp.Tests/MatchRecorder/`
- [x] 4.2 Add `MatchRecordServiceTests` (CRUD, event queries by card/reaction, cascade delete, optimistic concurrency conflict) in `tests/GitcgNetCord.MainApp.Tests/MatchRecorder/`
- [x] 4.3 Run `dotnet test --project tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj --configuration Release` and verify all tests pass
- [x] 4.4 Run `dotnet build GitcgNetCord.slnx --configuration Release --no-restore` and `dotnet test --solution GitcgNetCord.slnx --configuration Release --no-build` and verify full solution builds cleanly with zero warnings/errors and all tests pass

## Workflow follow-up

- Push `feat/match-recorder-phase-5` and open a stacked PR targeting `--base feat/match-recorder-phase-4`.
- Proceed to Phase 6 (update `MainApp/Dockerfile` for `GitcgEngine.csproj`, scope `hoyolab-web-auth` rate limiter, Blazor Quick-Log UI EN/VI, `localStorage` autosave, Sharing Code + `GitcgSkia` deck import, export endpoint).
