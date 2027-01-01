# Proposal

## Why

Issue #110 establishes a clean-room .NET 11 Genius Invokation TCG (GITCG) full simulator and match transcript recorder modeled conceptually on `piovium/genius-invokation` (AGPL-3.0) while preserving this repository's MIT license. Before implementing combat rules, card packs, notation/adapters, persistence, or the Blazor Quick-Log UI, we need a pure, dependency-free engine foundation (`src/GitcgEngine` + `tests/GitcgEngine.Tests`) that locks down the core domain model, partial-information types, command/event contracts, injectable RNG, and deterministic state machine skeleton on the long-lived `feat/match-recorder` integration branch.

## What Changes

- Add two new projects to `GitcgNetCord.slnx`:
  - `src/GitcgEngine/GitcgEngine.csproj` — pure `net11.0` class library with zero dependencies on Discord/NetCord, EF Core, ASP.NET Core, or SkiaSharp.
  - `tests/GitcgEngine.Tests/GitcgEngine.Tests.csproj` — xUnit v3 / MTP test project (`OutputType=Exe`, `xunit.v3`, `Microsoft.Testing.Extensions.TrxReport`) matching `tests/GitcgSkia.Tests`.
- Implement Phase 1 foundational engine primitives inside `src/GitcgEngine`:
  - Core domain enums (`PlayerId`, `ElementType`, `DiceType`, `GamePhase`, `SkillType`, `ActionCardType`, `ReactionType`, `RngMode`, `ChoiceKind`, `TargetKind`, `CounterKind`).
  - Explicit partial-information wrapper `MaybeKnown<T>` plus opaque-ID `CardInstance` and `DieInstance` models so hidden opponent hand cards and dice can stay `Unknown` and be revealed retrospectively without shifting slot identities.
  - Immutable-friendly game state model (`GameState`, `PlayerState`, `CharacterState`, `SummonInstance`, `SupportInstance`, `StatusInstance`, `PreparedSkillState`, `PendingChoice`, `DeckSetup`) tagged with `GameVersion` and board-cap constants (`Hand <= 10`, `Summon <= 4`, `Support <= 4`, `MaxRounds = 15`).
  - Polymorphic `MatchCommand` hierarchy (`System.Text.Json` `[JsonPolymorphic]`) including `StartMatchCommand`, `ResolveMulliganCommand`, `SelectStartingCharacterCommand`, `SubmitDiceRollCommand`, `UseSkillCommand`, `PlayCardCommand`, `TuneCardCommand`, `SwitchCharacterCommand`, `DeclareEndRoundCommand`, `SelectNextActiveAfterDefeatCommand`, `SubmitChoiceCommand`, `RevealHiddenCardCommand`, `RevealHiddenDieCommand`, `SupplyRngOutcomeCommand`, and `ConcedeCommand`.
  - Fine-grained polymorphic `MatchEvent` envelope and foundational lifecycle/RNG/reveal/action event records carrying `Sequence`, `SourceCommandSeq`, `Round`, `Phase`, `PlayerSide`, and optional `TimestampUtc`.
  - Injectable RNG abstraction (`IMatchRng`) with deterministic `SeededMatchRng` (SplitMix64/Xoshiro256**, platform-independent, no `System.Random`) and `ExternalMatchRng` (queued recorded outcomes or `Unknown` placeholders).
  - Core `MatchEngine` skeleton providing `Apply(MatchCommand)`, `RebuildFromCommands(IEnumerable<MatchCommand>)`, and `UndoLastCommand()` with deterministic setup/mulligan/starting-character/concede/reveal transitions and structured validation errors.
- Add Phase 1 unit tests in `tests/GitcgEngine.Tests` verifying `MaybeKnown<T>`, `SeededMatchRng` determinism, `ExternalMatchRng` partial info, setup/mulligan/starting-character/reveal/concede transitions, `UndoLastCommand`, `RebuildFromCommands` replay equivalence, and polymorphic JSON round-trips.
- No changes to `GitcgNetCord.Core`, `GitcgNetCord.MainApp`, `GitcgNetCord.MatchTracker`, `GitcgNetCord.InternalApi`, `AppHost`, Dockerfiles, or databases in this phase (Phase 1 introduces zero infrastructure requirements).

## Capabilities

### New Capabilities
- `gitcg-engine-foundation`: Pure .NET 11 GITCG engine core contracts and foundational state machine covering domain types, partial-information slots with retrospective reveal, polymorphic commands/events, injectable deterministic/external RNG, and command-sourced replay/undo.

### Modified Capabilities
- None. Existing bot, tracker, deck-scanner, and internal API capabilities are unaffected.

## Impact

- **New projects**: `src/GitcgEngine/GitcgEngine.csproj`, `tests/GitcgEngine.Tests/GitcgEngine.Tests.csproj`.
- **Modified solution file**: `GitcgNetCord.slnx`.
- **Infrastructure impact**: None (no PostgreSQL schema, Redis, Aspire AppHost, or secret changes; `MatchRecorderDbContext` belongs to Phase 5).
- **CI impact**: `ci.yml` already runs `dotnet build` and `dotnet test --solution GitcgNetCord.slnx` on `feat/match-recorder`; `MatchTracker` and `InternalApi` remain decoupled from `GitcgEngine.dll`.
- **Downstream phases unblocked**: Phase 2 (combat pipeline, reactions, board caps, `TriggerBus`), Phase 3 (hybrid card registry & MVP 4 decks), Phase 4 (notation, JSON transcript, `IExternalReplayAdapter`).
- **License**: Strictly clean-room C# authored under MIT; no code or data files copied from `piovium/genius-invokation` (AGPL-3.0).
