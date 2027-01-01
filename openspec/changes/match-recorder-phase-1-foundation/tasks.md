# Tasks

## 1. Solution & Project Scaffolding

- [x] 1.1 Create `src/GitcgEngine/GitcgEngine.csproj` (pure `net11.0` class library with zero dependencies outside BCL) and `tests/GitcgEngine.Tests/GitcgEngine.Tests.csproj` (`OutputType=Exe`, `xunit.v3`, `Microsoft.Testing.Extensions.TrxReport`, matching `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`) and verify both files exist
- [x] 1.2 Register both projects in `GitcgNetCord.slnx` under `/src/` and `/tests/` and verify `dotnet restore GitcgNetCord.slnx` succeeds with zero external package additions

## 2. Domain Model & Partial Information

- [x] 2.1 Implement core enums (`PlayerId`, `ElementType`, `DiceType`, `GamePhase`, `SkillType`, `ActionCardType`, `ReactionType`, `RngMode`, `ChoiceKind`, `TargetKind`, `CounterKind`) and `GameConstants` (`MaxHandSize = 10`, `MaxSummons = 4`, `MaxSupports = 4`, `MaxRounds = 15`, `DeckRoleCount = 3`, `DeckActionCount = 30`, `OpeningHandSize = 5`, `RoundDiceCount = 8`) in `src/GitcgEngine/Model/`
- [x] 2.2 Implement `MaybeKnown<T>`, `CardInstance`, `DieInstance`, `DeckSetup`, `StatusInstance`, `SummonInstance`, `SupportInstance`, `PreparedSkillState`, `PendingChoice`, `CharacterState`, `PlayerState`, and `GameState` in `src/GitcgEngine/Model/`
- [x] 2.3 Add `MaybeKnownAndModelTests` in `tests/GitcgEngine.Tests/` covering known/unknown state semantics, helper extensions, and deck setup invariants, and verify the tests pass

## 3. Polymorphic Commands, Events & JSON Serialization

- [x] 3.1 Implement `[JsonPolymorphic]` `MatchCommand` hierarchy (`StartMatchCommand`, `ResolveMulliganCommand`, `SelectStartingCharacterCommand`, `SubmitDiceRollCommand`, `UseSkillCommand`, `PlayCardCommand`, `TuneCardCommand`, `SwitchCharacterCommand`, `DeclareEndRoundCommand`, `SelectNextActiveAfterDefeatCommand`, `SubmitChoiceCommand`, `RevealHiddenCardCommand`, `RevealHiddenDieCommand`, `SupplyRngOutcomeCommand`, `ConcedeCommand`) in `src/GitcgEngine/Commands/`
- [x] 3.2 Implement `[JsonPolymorphic]` `MatchEvent` envelope and foundational event subtypes (`MatchStartedEvent`, `RoundStartedEvent`, `PhaseChangedEvent`, `CardDrawnEvent`, `CardDiscardedEvent`, `CardRevealedEvent`, `DiceRolledEvent`, `DiceRerolledEvent`, `DieRevealedEvent`, `CharacterSelectedEvent`, `MatchEndedEvent`, plus placeholder combat/action event contracts reserved for Phase 2) in `src/GitcgEngine/Events/`
- [x] 3.3 Implement `MaybeKnownJsonConverterFactory` and `EngineJsonDefaults.Options` in `src/GitcgEngine/Serialization/`
- [x] 3.4 Add `JsonSerializationTests` verifying round-trip serialization of every command/event subtype (including unknown and revealed `MaybeKnown<int>` and `DiceType.Unknown`) and verify the tests pass

## 4. Injectable RNG & Engine State Machine

- [x] 4.1 Implement `IMatchRng`, deterministic SplitMix64 `SeededMatchRng`, and `ExternalMatchRng` (queued outcomes + `Unknown` fallback) in `src/GitcgEngine/Rng/`, plus `RngTests` verifying cross-run seed determinism and external queue/placeholder behavior
- [x] 4.2 Implement `MatchStepResult` and `MatchEngine` in `src/GitcgEngine/Engine/` supporting `StartMatchCommand`, `ResolveMulliganCommand`, `SelectStartingCharacterCommand`, `RevealHiddenCardCommand`, `RevealHiddenDieCommand`, `SupplyRngOutcomeCommand`, `ConcedeCommand`, structured error codes for invalid/deferred Phase 2 commands, `UndoLastCommand()`, and `RebuildFromCommands(...)`
- [x] 4.3 Add `MatchEngineFoundationTests` covering valid/invalid setup, opening hand draw, mulligan, starting character selection to `RollPhase`, partial-info reveal & conflict rejection, concede, `UndoLastCommand()`, and `RebuildFromCommands(...)` equivalence, and verify the tests pass

## 5. Verification

- [x] 5.1 Run `dotnet test --project tests/GitcgEngine.Tests/GitcgEngine.Tests.csproj --configuration Release` and verify all Phase 1 tests pass (using `run-tests` conventions)
- [x] 5.2 Run `dotnet build GitcgNetCord.slnx --configuration Release --no-restore` and `dotnet test --solution GitcgNetCord.slnx --configuration Release --no-build` and verify the full solution builds and passes cleanly with zero regressions
- [x] 5.3 Verify `GitcgEngine.dll` has zero references to Discord/NetCord, EF Core, ASP.NET Core, or SkiaSharp, and neither `MatchTracker` nor `InternalApi` references `GitcgEngine`

## Workflow follow-up

- Commit Phase 1 implementation on a short-lived branch (e.g., `feat/match-recorder-phase-1`) and open a PR targeting `--base feat/match-recorder` linked to #110.
- After merge and green CI, archive `match-recorder-phase-1-foundation` before starting Phase 2 (`openspec-propose` for combat pipeline, reactions, board caps, and `TriggerBus`).
