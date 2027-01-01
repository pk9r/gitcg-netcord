## ADDED Requirements

### Requirement: Pure Engine Assembly Isolation
The `GitcgEngine` library MUST compile against `net11.0` with zero dependencies on Discord/NetCord, Entity Framework Core, ASP.NET Core, SkiaSharp, or existing repository projects.

#### Scenario: Solution builds without leaking engine assembly
- **WHEN** the solution is built and published
- **THEN** `GitcgEngine.dll` has no references to Discord, EF Core, ASP.NET Core, or SkiaSharp packages
- **AND** `MatchTracker` and `InternalApi` outputs do not include `GitcgEngine.dll`

### Requirement: Version-Tagged Match Initialization
The engine MUST require a `GameVersion`, an RNG mode (`Simulated` or `External`), and two valid deck setups (3 role cards and 30 action cards each) to start a match, and SHALL transition from `Setup` to `Mulligan` while emitting structured startup events.

#### Scenario: Valid match start in Simulated mode
- **WHEN** a `StartMatchCommand` with a seed, non-empty `GameVersion`, 3 roles and 30 action cards per side is applied
- **THEN** the engine initializes both players with 5 drawn opening-hand cards each
- **AND** `GameState.Phase` transitions to `Mulligan`
- **AND** the engine emits `MatchStartedEvent` and `CardDrawnEvent` entries referencing stable card instance IDs

#### Scenario: Invalid deck size is rejected
- **WHEN** a `StartMatchCommand` supplies a deck without exactly 3 role cards or 30 action cards
- **THEN** the command fails with a non-empty validation error code and message
- **AND** the engine state and event sequence remain unchanged

### Requirement: Partial Information and Retrospective Reveal
The engine MUST represent hidden hand cards and dice slots with explicit known/unknown state (`MaybeKnown<T>` / `DiceType.Unknown`) tied to stable slot identifiers, and SHALL support retrospective revelation without altering slot identities or breaking replay determinism.

#### Scenario: Unknown opponent card revealed later
- **WHEN** a match runs in `External` mode and an opponent draws a card with no known card ID recorded
- **THEN** the engine stores the hand slot as unknown with a unique `InstanceId`
- **AND** when `RevealHiddenCardCommand` supplies the actual `CardId` for that `InstanceId`
- **THEN** that slot becomes known, `CardRevealedEvent` is appended, and no other slot identity changes

#### Scenario: Unknown die revealed later
- **WHEN** a die slot holds `DiceType.Unknown` and `RevealHiddenDieCommand` supplies a concrete die type
- **THEN** the die slot updates to the concrete type and `DieRevealedEvent` is appended

#### Scenario: Invalid reveal target is rejected
- **WHEN** `RevealHiddenCardCommand` or `RevealHiddenDieCommand` references a missing slot ID or conflicts with an already-known different value
- **THEN** the command fails without mutating state or emitting events

### Requirement: Injectable Deterministic and External RNG
All randomness inside the engine MUST flow through an injectable RNG contract supporting deterministic seeded generation (`Simulated`) and externally supplied outcomes (`External`).

#### Scenario: Seeded replay produces identical output
- **WHEN** two engines execute the exact same command list with `RngMode.Simulated` and the same `ulong` seed
- **THEN** both engines produce identical final state snapshots and event streams

#### Scenario: External RNG uses supplied outcomes or unknown placeholders
- **WHEN** an engine operates in `RngMode.External` and a draw occurs with no queued card ID
- **THEN** the engine emits a `CardDrawnEvent` with an unknown `CardId` rather than generating a pseudo-random card

### Requirement: Setup Progression, Concede, Undo, and Replay Equivalence
The Phase 1 engine MUST validate mulligan, starting-character selection, and concede commands, MUST support `UndoLastCommand()`, and MUST reconstruct identical state and events via `RebuildFromCommands(...)`.

#### Scenario: Starting character selection transitions to RollPhase
- **WHEN** both players complete mulligan and select a valid non-defeated starting character index
- **THEN** `GameState.Phase` transitions to `RollPhase` and `Round` becomes `1`

#### Scenario: Concede finishes match immediately
- **WHEN** either player applies `ConcedeCommand` before the match has finished
- **THEN** `GameState.Phase` becomes `Finished`, `Winner` is set to the opposing player, and `MatchEndedEvent` is appended

#### Scenario: Undo and full rebuild match prior state
- **WHEN** several valid commands are applied, the last command is undone, and another engine replays the remaining command list via `RebuildFromCommands`
- **THEN** both engines hold identical `GameState` and emitted event sequences

#### Scenario: Out-of-phase or unimplemented Phase 2 commands fail cleanly
- **WHEN** a command is submitted in an invalid phase or targets a combat/card-resolution path deferred to Phase 2
- **THEN** the engine returns a failed step result with a structured error code and leaves state unchanged

### Requirement: Polymorphic Command and Event JSON Serialization
All `MatchCommand` and `MatchEvent` types MUST round-trip cleanly through `System.Text.Json` polymorphic serialization while preserving concrete subtypes, `GameVersion`, sequence numbers, and `MaybeKnown<T>` state.

#### Scenario: Command and event streams round-trip identically
- **WHEN** a recorded command list and emitted event list (including unknown and revealed entries) are serialized to JSON and deserialized
- **THEN** every entry retains its concrete subtype and field values
- **AND** replaying the deserialized command list reproduces the same final state
