# Tasks

## 1. Combat Contracts, Invariants & TriggerBus

- [x] 1.1 Add `HasRolledThisRound` to `PlayerState` and `PendingDefeatSwitchPlayer` to `GameState` in `src/GitcgEngine/Model/GameState.cs`
- [x] 1.2 Implement `DiceCost`, `DamageRequest`, `SkillExecutionSpec`, `ActionCardExecutionSpec`, and `IMatchRuleProvider` in `src/GitcgEngine/Engine/CombatModels.cs`
- [x] 1.3 Implement `RuleInvariants` (`AddCardToHand` overdraw burn, `AddSummon` cap 4, `AddSupport` cap 4, `CanPlayFood`/`Fullness`, `CanPlayArcaneLegend`, `DecrementCounter`, `PreparedSkillState` helpers) in `src/GitcgEngine/Engine/RuleInvariants.cs`
- [x] 1.4 Implement `DicePaymentValidator` (Omni, matching, unaligned, and `DiceType.Unknown` in `External` mode) in `src/GitcgEngine/Engine/DicePaymentValidator.cs`
- [x] 1.5 Implement priority-ordered `TriggerBus` and `TriggerContext` in `src/GitcgEngine/Engine/TriggerBus.cs`

## 2. CombatPipeline & Elemental Reaction Matrix

- [x] 2.1 Implement `CombatPipeline` in `src/GitcgEngine/Engine/CombatPipeline.cs` covering all 11 official elemental reactions, aura persistence rules (`Anemo`/`Geo` never stick), `Frozen` shatter bonus, `crystallize_shield`, `dendro_core`, `catalyzing_field`, `burning_flame`, piercing damage bypass, standby propagation, defeat clearing, and match-end check
- [x] 2.2 Add `ElementalReactionTests` in `tests/GitcgEngine.Tests/` verifying every reaction pair, aura rules, piercing bypass, Overloaded forced switch, Swirl standby propagation, and victory on 3rd defeat, and verify tests pass

## 3. MatchEngine Roll, Action & End Phase Integration

- [x] 3.1 Wire `SubmitDiceRollCommand`, `UseSkillCommand`, `PlayCardCommand`, `TuneCardCommand`, `SwitchCharacterCommand`, `DeclareEndRoundCommand`, `SelectNextActiveAfterDefeatCommand`, and `SubmitChoiceCommand` into `MatchEngine` (including End Phase summon ticks, duration decay, `Fullness` reset, 2-card draw, and `MaxRounds = 15` termination)
- [x] 3.2 Update `MatchEngineFoundationTests` where the Phase 1 deferred-command test expected `NOT_IMPLEMENTED_PHASE` so it verifies real Phase 2 phase/dice validation
- [x] 3.3 Add `PhaseAndDiceTests` covering Roll/reroll/Action transition, Omni/matching/unaligned/`Unknown` dice payment, tuning (fast), switching (combat vs fast), `frozen` blocking skills, defeat replacement, End Phase summon ordering, max rounds finish, and undo/rebuild across Phase 2 commands, and verify tests pass
- [x] 3.4 Add `BoardCapsAndChoiceTests` covering `Hand <= 10` overdraw burn, `Summon <= 4`, `Support <= 4`, `Fullness` (1 food/char/round), `Arcane Legend` (1/game), `Usage` vs `DurationRounds` counters, `PreparedSkillState`, and `PendingChoice` + `SubmitChoiceCommand` pause/resume, and verify tests pass

## 4. Verification

- [x] 4.1 Run `dotnet test --project tests/GitcgEngine.Tests/GitcgEngine.Tests.csproj --configuration Release` and verify all Phase 1 + Phase 2 tests pass
- [x] 4.2 Run `dotnet build GitcgNetCord.slnx --configuration Release --no-restore` and `dotnet test --solution GitcgNetCord.slnx --configuration Release --no-build` and verify full solution builds cleanly with zero warnings/errors and all tests pass
- [x] 4.3 Confirm `GitcgEngine` still has zero external NuGet/project dependencies and `MatchTracker`/`InternalApi` outputs exclude `GitcgEngine.dll`

## Workflow follow-up

- Push `feat/match-recorder-phase-2` and open a stacked PR targeting `--base feat/match-recorder-phase-1` (retarget to `feat/match-recorder` once PR #118 merges).
- After both PRs merge, archive both OpenSpec changes and begin Phase 3 (`openspec-propose` for hybrid card definitions & 4 MVP meta decks).
