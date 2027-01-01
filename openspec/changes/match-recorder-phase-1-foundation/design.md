# Design

## Context

See `proposal.md` (Why) and GitHub Issue #110 for the overall Match Recorder plan and long-term isolation strategy on `feat/match-recorder`.

Key constraints from the repository:
- Target framework is `net11.0` with Central Package Management (`Directory.Packages.props`).
- Test projects use **xUnit v3** (`xunit.v3` 4.0.4 + `Microsoft.Testing.Extensions.TrxReport` 2.5.3, `OutputType=Exe`) under Microsoft Testing Platform (`dotnet test --solution GitcgNetCord.slnx`).
- `GitcgNetCord.MatchTracker` and `GitcgNetCord.InternalApi` reference `GitcgNetCord.Core`, and `ci.yml` `docker-smoke` verifies they exclude `GitcgEngine.dll`.
- `piovium/genius-invokation` is AGPL-3.0; `gitcg-netcord` is MIT. All code is clean-room C#.

## Goals / Non-Goals

**Goals:**
- Provide a pure, self-contained `src/GitcgEngine` class library with zero external runtime packages beyond the .NET 11 BCL.
- Lock down stable domain models, partial-information wrappers, polymorphic command/event contracts, deterministic PRNG, and replay/undo semantics before building Phase 2 combat/reaction rules.
- Support future video/live-stream ingestion purely through the existing `MatchCommand` + `IMatchRng` + `MaybeKnown<T>` boundary (no speculative CV interfaces).
- Reserve exact model structures needed by Phase 2 (`PendingChoice`, `PreparedSkillState`, board-cap constants `Hand <= 10`, `Summon <= 4`, `Support <= 4`, `MaxRounds = 15`, `CounterKind`).

**Non-Goals:**
- Damage calculation, elemental aura application, elemental reactions, `TriggerBus`, or End Phase summon execution (Phase 2).
- Card JSON metadata packs and C# rule handlers (Phase 3).
- Compact Notation formatter/parser, EN/VI event localizer, or `IExternalReplayAdapter` (Phase 4).
- `MatchRecorderDbContext`, EF migrations, operator auth, or Blazor UI (Phases 5–6).
- Any modifications to `MainApp`, `Core`, `MatchTracker`, `InternalApi`, or Dockerfiles.

## Decisions

### 1. Pure Library Placement & Solution Wiring
- Create `src/GitcgEngine/GitcgEngine.csproj` and `tests/GitcgEngine.Tests/GitcgEngine.Tests.csproj` (following `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj` exactly for xUnit v3 + MTP compatibility).
- Add both to `GitcgNetCord.slnx` under `/src/` and `/tests/`.
- Keep `MainApp` unreferenced to `GitcgEngine` until Phase 6 (so `MainApp/Dockerfile` does not need edits in Phase 1).

### 2. Explicit Partial Information (`MaybeKnown<T>`) & Stable Slot IDs
- Every `CardInstance` carries an opaque monotonically increasing `InstanceId` assigned when the slot enters hand/deck, paired with `MaybeKnown<int> CardId`.
- Every `DieInstance` carries an opaque `DieId` and `DiceType` (which allows `DiceType.Unknown`).
- Retrospective reveals (`RevealHiddenCardCommand`, `RevealHiddenDieCommand`) update the existing slot in place by ID, reject conflicts with already-known different values, and append `CardRevealedEvent` / `DieRevealedEvent` so full event history remains immutable and auditable.
- Alternative considered: sentinel `-1` card IDs. Rejected because explicit `MaybeKnown<T>` prevents accidental arithmetic/lookup bugs and makes JSON semantics unambiguous.

### 3. Platform-Independent Deterministic PRNG (`SeededMatchRng`)
- Implement `SeededMatchRng` using **SplitMix64** (pure bitwise arithmetic over `ulong`, zero allocations) rather than `System.Random`, guaranteeing identical dice/shuffle/choice sequences across .NET versions and OS platforms.
- `ExternalMatchRng` holds explicit per-player queued card IDs, dice rolls, and random-index outcomes supplied via commands; missing entries yield `Unknown` placeholders when partial info is permitted.

### 4. Polymorphic `System.Text.Json` Contracts
- Decorate `MatchCommand` and `MatchEvent` base records with `[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]` and explicit `[JsonDerivedType(..., "<stableName>")]` attributes using lowercase snake/kebab discriminator strings independent of CLR type renaming.
- Provide a shared `EngineJsonDefaults.Options` helper (using `JsonNamingPolicy.CamelCase` and string enum conversion) so Phase 4 serializers, Phase 5 `MatchRecordEvent.PayloadJson`, and Phase 1 tests share one canonical wire contract.
- Include a custom `MaybeKnownJsonConverterFactory` so `MaybeKnown<int>` serializes cleanly as `null` when unknown or the integer value when known.

### 5. Immutable-Friendly State & Command-Sourced Undo/Replay
- Represent `GameState` and child collections with immutable records/lists so snapshots returned by `Apply(...)` cannot be mutated externally.
- Store accepted command history inside `MatchEngine` (`IReadOnlyList<MatchCommand>`).
- `UndoLastCommand()` replays accepted commands `0..N-2` deterministically (GITCG matches average ~50–150 commands, so replay takes sub-millisecond time while eliminating inverse-mutation bugs).
- `RebuildFromCommands(IEnumerable<MatchCommand>)` constructs a fresh engine state and event stream from genesis, guaranteeing replay equivalence.
- Note: In Phase 1, commands that belong to Phase 2 action/combat resolution (`UseSkillCommand`, `PlayCardCommand`, `TuneCardCommand`, `SwitchCharacterCommand`, `DeclareEndRoundCommand`, `SelectNextActiveAfterDefeatCommand`, `SubmitChoiceCommand`) return a clean failure with error code `NOT_IMPLEMENTED_PHASE` (or `INVALID_PHASE` when issued outside `ActionPhase`) so downstream contracts are frozen early without faking combat math.

## Risks / Trade-offs

- **Command/Event schema churn during Phase 2–3** → Keep discriminator strings explicit and version-tag transcript payloads (`SchemaVersion = 1` in Phase 4); Phase 1 contracts live inside `feat/match-recorder` before any production DB rows exist.
- **Replay cost for `UndoLastCommand()`** → Acceptable for ~50–150 command matches; periodic snapshots can be added later only if profiling warrants it.
- **Deferring `MainApp/Dockerfile` change** → Phase 1 does not reference `GitcgEngine` from `MainApp`, so `docker-smoke` stays green; Issue #110 tracks adding `COPY ["src/GitcgEngine/GitcgEngine.csproj", "src/GitcgEngine/"]` when `MainApp` references it.
- **xUnit v3 / MTP CI syntax** → Match `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj` (`<OutputType>Exe</OutputType>`, `xunit.v3`, `Microsoft.Testing.Extensions.TrxReport`) so `dotnet test --solution GitcgNetCord.slnx` discovers and runs all tests identically locally and in CI.
