# Proposal

## Why

Phases 1–4 completed the pure `GitcgEngine` simulator, combat/reaction loop, MVP 4-deck card pack, JSON transcript serializer, Compact Notation formatter, and EN/VI event formatter. Phase 5 adds **isolated PostgreSQL persistence** inside `src/GitcgNetCord.MainApp` (without touching `GitcgNetCord.Core`, `AppDbContext`, `MatchTracker`, or `InternalApi`), a read-only `IGameVersionProvider`, the `MatchRecorder:Enabled` feature flag (default `false`), and **fail-closed per-circuit Operator Token auth** with brute-force throttling.

## What Changes

- Add normalized 2-table entities inside `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/Persistence/`:
  - `MatchRecord` (`Id` `uuidv7()`, `Title`, `GameVersion`, `RngMode`, `Seed`, `Status`, player names/roles/decks/sharing codes, `WinnerSide`, `TotalRounds`, `IsPartialInfo`, `CommandsJson` `jsonb`, `ConcurrencyVersion` optimistic concurrency token, timestamps).
  - `MatchRecordEvent` (`Id` `uuidv7()`, FK `MatchRecordId` cascade delete, `Sequence`, `SourceCommandSeq`, `Round`, `Phase`, `PlayerSide`, `EventType`, `PrimaryCardId`, `ReactionType`, `TargetCharacterCardId`, `DamageAmount`, `PayloadJson` `jsonb`).
- Add isolated `MatchRecorderDbContext` (schema `match_recorder`, custom history table `match_recorder.__EFMigrationsHistory_MatchRecorder`) and `MatchRecorderDbContextFactory` (`IDesignTimeDbContextFactory<MatchRecorderDbContext>`). Zero edits to `AppDbContext.cs` or `AppDbContextModelSnapshot.cs`.
- Generate EF Core migration via `dotnet ef migrations add AddMatchRecorderSchema --context MatchRecorderDbContext --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp --output-dir Migrations/MatchRecorder`.
- Add `MatchRecordService` (CRUD, event query by card/reaction, atomic event replacement on update, optimistic concurrency enforcement).
- Add `IGameVersionProvider` / `GameVersionProvider` reading the latest `AppDbContext.GameVersions` row with fallback to `MatchRecorder:DefaultGameVersion` (zero cross-DbContext FKs).
- Add `MatchRecorderOptions` (`Enabled = false` default, `OperatorToken`, `DefaultGameVersion`, `MaxUploadBytes`, `MaxFailedTokenAttempts`, `TokenLockoutMinutes`).
- Add `MatchRecorderOperatorAuthService` (scoped per SignalR circuit, constant-time SHA-256 `FixedTimeEquals`, brute-force attempt throttling/lockout, fail-closed when `OperatorToken` is empty/unset).
- Wire conditional registration in `Program.cs` / `Extensions.cs` so `MatchRecorderDbContext` and `MatchRecordService` are registered only when `MatchRecorder:Enabled` is `true` (and `useExternalBackingServices` is `true`).
- Add `MatchRecorderOperatorAuthServiceTests` and `MatchRecordServiceTests` in `tests/GitcgNetCord.MainApp.Tests/MatchRecorder/`.

## Capabilities

### New Capabilities
- `match-recorder-persistence-and-auth`: Isolated `match_recorder` PostgreSQL persistence (`MatchRecords` + `MatchRecordEvents`, optimistic concurrency, card/reaction queries), feature-flag dark launch (`MatchRecorder:Enabled = false`), `GameVersions` read-only default lookup, and fail-closed per-circuit operator token auth with brute-force lockout.

### Modified Capabilities
- None.

## Impact

- **Modified project**: `src/GitcgNetCord.MainApp` (new `Configuration/MatchRecorderOptions.cs`, `Infrastructure/MatchRecorder/*`, `Migrations/MatchRecorder/*`, conditional DI in `Program.cs` & `Extensions.cs`).
- **Modified test project**: `tests/GitcgNetCord.MainApp.Tests` (new `MatchRecorder/` tests).
- **Infrastructure impact**: Adds new isolated PostgreSQL schema `match_recorder` and history table `__EFMigrationsHistory_MatchRecorder` inside existing `gitcgnetcorddb` (no runtime migrations; applied via `dotnet ef database update --context MatchRecorderDbContext` only when enabling `MatchRecorder:Enabled = true`). No new Aspire resources, Redis keys, or secrets required while disabled; `MatchRecorder:OperatorToken` is optional and fails closed.
- **Unchanged**: `GitcgNetCord.Core`, `AppDbContext`, `AppDbContextModelSnapshot.cs`, `MatchTracker`, `InternalApi`, `GitcgEngine`, Dockerfiles.
