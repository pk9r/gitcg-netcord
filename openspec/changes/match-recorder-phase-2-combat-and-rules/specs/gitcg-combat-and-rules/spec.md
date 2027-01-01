## ADDED Requirements

### Requirement: Elemental Aura and Full Reaction Matrix
The combat pipeline MUST apply aura elements (`Cryo`, `Hydro`, `Pyro`, `Electro`, `Dendro`) on non-piercing hits, MUST NOT leave `Anemo` or `Geo` as persistent auras, and MUST resolve all 11 official elemental reactions with their damage bonuses, aura consumption, and secondary effects.

#### Scenario: Amplifying and transformative reactions consume aura
- **WHEN** Pyro hits a character with Cryo aura (`Melt`) or Hydro aura (`Vaporize`)
- **THEN** final damage increases by `+2`, the aura is consumed, and `ElementalReactionTriggeredEvent` is emitted
- **WHEN** Electro hits Pyro (`Overloaded`)
- **THEN** final damage increases by `+2`, aura is consumed, and the opposing player's active character is forced to switch to the next alive standby character if one exists

#### Scenario: Standby piercing and swirl propagation
- **WHEN** `Superconduct` or `ElectroCharged` triggers on the opponent's active character
- **THEN** final damage increases by `+1` and all opposing alive standby characters take `1` piercing damage
- **WHEN** `Swirl` triggers on an aura (`Cryo`, `Hydro`, `Pyro`, or `Electro`)
- **THEN** aura is consumed and all opposing alive standby characters take `1` elemental damage of the swirled element

#### Scenario: Status-producing reactions
- **WHEN** `Frozen` triggers (`Cryo` + `Hydro`)
- **THEN** final damage increases by `+1` and the target receives the `frozen` status preventing skill actions
- **WHEN** `Crystallize`, `Bloom`, `Quicken`, or `Burning` triggers
- **THEN** final damage increases by `+1`, aura is consumed, and the corresponding team status or summon (`crystallize_shield`, `dendro_core`, `catalyzing_field`, or `burning_flame`) is created

#### Scenario: Piercing damage bypasses modifiers, shields, and reactions
- **WHEN** piercing damage is applied to a character with an elemental aura and active shield
- **THEN** shields and damage modifiers are ignored, no elemental reaction triggers, no aura is applied, and HP decreases by the exact piercing amount

### Requirement: Roll Phase and Dice Payment Validation
The engine MUST resolve initial 8-die rolls, rerolls, and dice cost payments in `RollPhase` and `ActionPhase`, transitioning from `RollPhase` to `ActionPhase` once both players finish rolling and rerolls.

#### Scenario: Both players roll and complete reroll phase
- **WHEN** both players submit initial 8-die rolls (or auto-roll in `Simulated` mode) and exhaust or skip rerolls
- **THEN** `DiceRolledEvent` / `DiceRerolledEvent` are emitted and `GameState.Phase` transitions to `ActionPhase`

#### Scenario: Dice cost validation supports Omni, matching, unaligned, and Unknown dice
- **WHEN** a command pays a skill/card cost with matching-element dice, `Omni` dice, or `DiceType.Unknown` in `External` mode
- **THEN** payment succeeds, spent dice are removed, and `DiceSpentEvent` is emitted
- **WHEN** a command supplies insufficient dice or mismatched concrete elements
- **THEN** payment fails cleanly with no state mutation

### Requirement: Action Phase Turn Flow and Status Enforcement
The engine MUST enforce turn ownership, Fast vs Combat Actions, `frozen` restrictions, tuning, switching, end-round declaration, and forced post-defeat character selection during `ActionPhase`.

#### Scenario: Frozen character cannot declare skills
- **WHEN** an active character with the `frozen` status attempts `UseSkillCommand`
- **THEN** the command fails with `CHARACTER_FROZEN` and leaves state unchanged

#### Scenario: Combat switch passes turn while tune stays fast
- **WHEN** a player performs `TuneCardCommand`
- **THEN** the card is discarded, the die converts to the target element, and the same player retains the turn
- **WHEN** a player performs a non-fast `SwitchCharacterCommand`
- **THEN** the active character changes, 1 die is spent, and the turn passes to the opponent if the opponent has not ended the round

#### Scenario: Defeated active character requires replacement before resuming
- **WHEN** an attack defeats the opponent's active character while alive standby characters remain
- **THEN** `PendingDefeatSwitchPlayer` is set and the opponent must execute `SelectNextActiveAfterDefeatCommand` before normal actions continue

#### Scenario: Defeating all three characters ends the match
- **WHEN** a player's third character reaches `0` HP
- **THEN** `GameState.Phase` transitions to `Finished`, `Winner` is set to the opposing player, and `MatchEndedEvent` is emitted

### Requirement: Board Caps, Counters, End Phase, and PendingChoice
The engine MUST enforce `Hand <= 10` (excess burned), `Summon <= 4`, `Support <= 4`, `Round <= 15`, `Fullness` (1 food/character/round), `Arcane Legend` (1/game), `Usage` vs `DurationRounds` counter ticks, and `PendingChoice` pause/resume via `SubmitChoiceCommand`.

#### Scenario: Overdraw beyond 10 hand cards is burned
- **WHEN** a player with 10 cards in hand draws a card
- **THEN** the card goes directly to `DiscardPile`, hand size stays 10, and `CardDrawnEvent` records `OverdrawnBurned = true`

#### Scenario: Summon and support caps are enforced
- **WHEN** a player already has 4 distinct summons or 4 supports and attempts to add a 5th distinct one
- **THEN** the existing 4 entries remain intact and the cap is never exceeded

#### Scenario: End Phase executes summons, ticks durations, draws 2 cards, and enforces max rounds
- **WHEN** both players execute `DeclareEndRoundCommand`
- **THEN** summons trigger in slot order (starting with `FirstPlayerNextRound`), `frozen` clears, `DurationRounds` statuses tick down, `IsFullThisRound` resets, and if `Round < 15` the next round starts with 2 cards drawn per player
- **WHEN** `Round >= 15` finishes End Phase with no winner
- **THEN** `GameState.Phase` transitions to `Finished` with `EndReason = "max_rounds"`

#### Scenario: PendingChoice pauses actions until SubmitChoiceCommand resolves it
- **WHEN** `GameState.PendingChoice` is active and a player submits an unrelated action command
- **THEN** the command fails with `PENDING_CHOICE_ACTIVE`
- **WHEN** the prompted player submits a valid `SubmitChoiceCommand`
- **THEN** `PendingChoice` clears and `ChoiceSubmittedEvent` is emitted
