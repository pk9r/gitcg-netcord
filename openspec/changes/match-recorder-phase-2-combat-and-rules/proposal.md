# Proposal

## Why

With Phase 1 (`match-recorder-phase-1-foundation`) establishing pure engine types, partial information, polymorphic commands/events, and injectable RNG, Phase 2 completes the core Genius Invokation TCG rules loop so matches can progress deterministically from `RollPhase` through `ActionPhase` and `EndPhase` with accurate combat math, elemental reactions, board caps, and mid-resolution choice handling before Phase 3 adds the 4 MVP meta decks.

## What Changes

- Implement **`CombatPipeline`** covering base damage, outgoing modifiers, elemental aura persistence/application, all 11 official elemental reactions (`Melt`, `Vaporize`, `Overloaded`, `Superconduct`, `ElectroCharged`, `Frozen`, `Swirl`, `Crystallize`, `Bloom`, `Quicken`, `Burning`), `Frozen` shatter bonus, `Dendro Core` / `Catalyzing Field` consumption, shield absorption, piercing damage bypass, character defeat handling, and win-condition detection.
- Implement **`TriggerBus`** ordered hook lifecycle (`OnRoundStart`, `OnActionPhaseStart`, `OnBeforeSkill`, `OnAfterSkill`, `OnBeforeCardPlay`, `OnAfterCardPlay`, `OnBeforeSwitch`, `OnAfterSwitch`, `OnModifyOutgoingDamage`, `OnModifyIncomingDamage`, `OnAfterReaction`, `OnEndPhase`, `OnCharacterDefeated`, `OnBeforeDiceSpend`).
- Implement **`RuleInvariants`** enforcing official board caps and counters: `Hand <= 10` (overdraw burn), `Summon <= 4`, `Support <= 4`, `Round <= 15`, `Fullness` (1 food/character/round), `Arcane Legend` (1/game), and `Usage` vs `DurationRounds` vs `Stack` counter lifecycles, plus `PreparedSkillState` helpers.
- Implement **`DicePaymentValidator`** supporting Omni, matching-element, unaligned/any-element costs, and `DiceType.Unknown` consumption in `External` mode.
- Complete **`MatchEngine`** phase transitions for `SubmitDiceRollCommand`, `UseSkillCommand`, `PlayCardCommand`, `TuneCardCommand`, `SwitchCharacterCommand`, `DeclareEndRoundCommand`, `SelectNextActiveAfterDefeatCommand`, and `SubmitChoiceCommand`, backed by an injectable `IMatchRuleProvider` seam for Phase 3 card packs.
- Add minor state flag `HasRolledThisRound` on `PlayerState` and optional `PendingDefeatSwitchPlayer` on `GameState` (defaulted for backwards compatibility with Phase 1 serialized fixtures).
- Add comprehensive Phase 2 unit tests: `ElementalReactionTests`, `PhaseAndDiceTests`, and `BoardCapsAndChoiceTests`.

## Capabilities

### New Capabilities
- `gitcg-combat-and-rules`: Full GITCG combat pipeline, elemental reaction matrix, ordered trigger lifecycle, Roll/Action/End phase execution, dice cost validation, board caps, and mid-resolution choice handling.

### Modified Capabilities
- None. Phase 1 foundation specs remain valid; `gitcg-engine-foundation` deferred-command scenario updates are kept cleanly scoped to Phase 2 tests and implementation without modifying Phase 1's unmerged PR #118 artifacts.

## Impact

- **Modified project**: `src/GitcgEngine` (new `CombatPipeline`, `TriggerBus`, `RuleInvariants`, `DicePaymentValidator`, `CombatModels`, and updated `GameState` / `MatchEngine`).
- **Modified test project**: `tests/GitcgEngine.Tests` (new `ElementalReactionTests`, `PhaseAndDiceTests`, `BoardCapsAndChoiceTests`, and updated deferred-command assertion in `MatchEngineFoundationTests`).
- **Infrastructure impact**: None (zero DB, Aspire, Docker, Discord, or UI changes).
- **Stacked branch note**: Branched from `feat/match-recorder-phase-1` (PR #118) while open.
