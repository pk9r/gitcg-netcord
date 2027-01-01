## ADDED Requirements

### Requirement: Isolated MatchRecorderDbContext and Migrations
Match Recorder persistence MUST use a dedicated `MatchRecorderDbContext` in `GitcgNetCord.MainApp` targeting PostgreSQL schema `match_recorder` with history table `__EFMigrationsHistory_MatchRecorder` and migrations under `Migrations/MatchRecorder/`, leaving `AppDbContext` and `GitcgNetCord.Core` completely unmodified.

#### Scenario: Migration tooling operates independently of AppDbContext
- **WHEN** `dotnet ef migrations has-pending-model-changes --context MatchRecorderDbContext --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` is executed
- **THEN** it completes cleanly with no pending model changes and does not alter `AppDbContextModelSnapshot.cs`

### Requirement: Feature-Flagged Dark Launch
`MatchRecorder:Enabled` MUST default to `false`, and `MatchRecorderDbContext` plus write services MUST remain unregistered when the flag is disabled.

#### Scenario: Disabled feature flag leaves runtime unaffected
- **WHEN** `MainApp` starts with default configuration (`MatchRecorder:Enabled = false`)
- **THEN** `MatchRecorderDbContext` is not registered and no `match_recorder` database access occurs at startup

### Requirement: Normalized Two-Table Persistence with Optimistic Concurrency
The persistence layer MUST store match metadata in `MatchRecords` and ordered events in `MatchRecordEvents` (1 row per event, cascade delete), support queries by card ID and reaction type, and reject conflicting concurrent updates.

#### Scenario: CRUD, event queries, and cascade delete succeed
- **WHEN** a `MatchRecord` and its `MatchRecordEvent` rows are created, queried by `PrimaryCardId` and `ReactionType`, updated with a replacement event stream, and deleted
- **THEN** all rows persist and query in sequence order, updates increment `ConcurrencyVersion`, and deleting the parent record removes its events

#### Scenario: Stale concurrency version fails update
- **WHEN** two callers load the same `MatchRecord` at `ConcurrencyVersion = 1` and both attempt `UpdateAsync`
- **THEN** the first update succeeds (`ConcurrencyVersion = 2`) and the second throws `DbUpdateConcurrencyException`

### Requirement: Fail-Closed Per-Circuit Operator Token Authentication
Server write authorization MUST compare the submitted token in constant time against `MatchRecorder:OperatorToken`, keep unlocked state strictly in-memory per scoped circuit, fail closed when unconfigured, and throttle/lock out repeated failed attempts.

#### Scenario: Unconfigured OperatorToken fails closed
- **WHEN** `MatchRecorder:OperatorToken` is null, empty, or whitespace
- **THEN** `TryUnlock(anyToken)` returns `false`, `IsConfigured` is `false`, and `IsUnlocked` stays `false`

#### Scenario: Valid token unlocks only current circuit and Lock clears it
- **WHEN** `TryUnlock(validToken)` is called on circuit A
- **THEN** circuit A becomes unlocked while a separate circuit B remains locked
- **AND** calling `Lock()` clears circuit A's unlocked state

#### Scenario: Repeated invalid tokens trigger temporary lockout
- **WHEN** invalid tokens are submitted `MaxFailedTokenAttempts` times consecutively
- **THEN** subsequent calls (even with the valid token) are rejected with lockout until `TokenLockoutMinutes` elapses

### Requirement: GameVersions Default Lookup Without Cross-Context Foreign Key
The default `gameVersion` resolver MUST read the latest `GameVersions` entry from `AppDbContext` read-only and fall back to `MatchRecorder:DefaultGameVersion` when unavailable or empty.

#### Scenario: Falls back cleanly when GameVersions table is empty
- **WHEN** `AppDbContext.GameVersions` contains no rows
- **THEN** `IGameVersionProvider.GetDefaultGameVersionAsync()` returns `MatchRecorderOptions.DefaultGameVersion`
