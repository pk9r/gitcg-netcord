# Design

## Context

Builds on Phases 1–4 (`feat/match-recorder-phase-4`, PR #121). `GitcgNetCord.Core` is referenced by `MatchTracker` and `InternalApi`, so all Match Recorder persistence lives inside `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/Persistence/` to keep `Core`, `MatchTracker`, and `InternalApi` untouched.

## Goals / Non-Goals

**Goals:**
- Fully isolated `MatchRecorderDbContext` + `MatchRecorderDbContextFactory` + migration under `Migrations/MatchRecorder/`.
- Safe dark launch via `MatchRecorder:Enabled = false`.
- Optimistic concurrency that works identically on PostgreSQL and EF Core InMemory tests.
- Constant-time, fail-closed, per-circuit `OperatorToken` auth with brute-force lockout.
- Read-only `IGameVersionProvider` querying `AppDbContext.GameVersions` with config fallback.

**Non-Goals:**
- Blazor pages, `localStorage` draft autosave, deck import service, export endpoint, or rate-limiter scoping (Phase 6).
- Any runtime database migration (`Database.Migrate()` / `EnsureCreated()` are strictly forbidden).

## Decisions

### 1. Explicit `int ConcurrencyVersion` Token (PostgreSQL + InMemory Compatible)
- Use `public int ConcurrencyVersion { get; set; } = 1;` configured with `.IsConcurrencyToken()` instead of PostgreSQL-only `xmin`.
- Works identically under Npgsql PostgreSQL AND EF Core InMemory in `MainApp.Tests`.
- `MatchRecordService.UpdateAsync` compares against `expectedVersion` and increments `ConcurrencyVersion` atomically inside a transaction (or throws `DbUpdateConcurrencyException` immediately on mismatch).

### 2. Schema & History Table Isolation
- `modelBuilder.HasDefaultSchema("match_recorder")`.
- Both `Program.cs` and `MatchRecorderDbContextFactory` configure:
  ```csharp
  npgsql.MigrationsAssembly("GitcgNetCord.MainApp");
  npgsql.MigrationsHistoryTable("__EFMigrationsHistory_MatchRecorder", "match_recorder");
  ```
- Keeps `public.__EFMigrationsHistory` and `AppDbContextModelSnapshot.cs` 100% untouched.

### 3. Constant-Time Token Verification + Lockout
- Hash both expected and supplied tokens with `SHA256.HashData` (UTF-8) before calling `CryptographicOperations.FixedTimeEquals` so neither token contents nor token lengths leak timing information.
- Track `_failedAttempts` and `_lockoutUntilUtc` per scoped service instance using injectable `TimeProvider` (defaults to `TimeProvider.System`).
- Never log token values or pass them through URL query strings.
- Store `MatchRecorder:OperatorToken` in OpenBao / user-secrets / environment variables only.

### 4. Keeping `GitcgEngine` Unreferenced in Phase 5
- `MatchRecord` stores `CommandsJson` (`string`) and `MatchRecordEvent` stores `PayloadJson` (`string`), keeping `MainApp` free of a `GitcgEngine` project reference until Phase 6 (when Blazor UI actually drives `MatchEngine`). Thus `MainApp/Dockerfile` remains untouched in Phase 5.
