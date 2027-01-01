## ADDED Requirements

### Requirement: Versioned Hybrid Card Registry
The engine MUST index role and action card definitions by `(GameVersion, CardId)` and load versioned metadata packs from embedded JSON resources while binding executable rule handlers in C#.

#### Scenario: Load embedded metadata pack for current version
- **WHEN** `CardDefinitionRegistry` loads the embedded `"current"` pack
- **THEN** all 12 MVP character definitions and all 50 MVP action card definitions are registered with their exact HoYoLAB `ItemId`, `Element`, `MaxHp`, `MaxEnergy`, `CardType`, and `DiceCost`

#### Scenario: Unknown version or card ID fails cleanly
- **WHEN** a caller queries a missing `(GameVersion, CardId)` entry
- **THEN** the registry returns `null` rather than throwing

#### Scenario: Registry satisfies IMatchRuleProvider seam
- **WHEN** `MatchEngine` is constructed with a `CardDefinitionRegistry`
- **THEN** character elements, skill specs, action card specs, triggers, and choice continuations resolve directly from the registry without modifying `MatchEngine`

### Requirement: Complete MVP Four-Deck Coverage
Every role card ID and action card ID from the four selected MVP sharing codes in Issue #110 MUST resolve to a metadata definition and executable handler.

#### Scenario: All four MVP deck rosters resolve cleanly
- **WHEN** the 12 unique character IDs and 50 unique action card IDs across decks 1–4 are checked against `MvpCurrentPack.CreateRegistry()`
- **THEN** every role provides at least Normal Attack, Elemental Skill, and Elemental Burst definitions
- **AND** every action card provides a valid `ActionCardExecutionSpec` with matching `DiceCost` and `ActionCardType`

#### Scenario: Unverified newer-patch effects are flagged explicitly
- **WHEN** a newer-patch card uses a baseline effect handler awaiting live in-game text verification
- **THEN** its metadata record carries `IsEffectVerified = false` so maintainers can audit and refine it transparently

### Requirement: Reusable Fluent Rule Handler Primitives
Rule handlers MUST execute through reusable context extensions that honor engine invariants (`MaxHandSize`, `MaxSummons`, `MaxSupports`, `CombatPipeline`, `TriggerBus`, and `PendingChoice`).

#### Scenario: Core primitives enforce invariants and emit structured events
- **WHEN** a card handler calls `DrawCards`, `GenerateDice`, `Heal`, `GainEnergy`, `AddSummon`, `AddSupport`, `AddTeamStatus`, `ForceSwitch`, `PrepareSkill`, or `PromptChoice`
- **THEN** state updates obey official board caps and emit the corresponding typed `MatchEvent` records

### Requirement: Core Tournament Staple Action Cards Execute Accurately
Key tournament staples in the MVP pack MUST produce accurate observable game effects when played through `MatchEngine`.

#### Scenario: Draw, dice fixing, fast-switch, and defense staples execute correctly
- **WHEN** `Strategize` (`332004`) is played
- **THEN** the player draws 2 cards (respecting hand cap 10)
- **WHEN** `The Bestest Travel Companion!` (`332001`) is played
- **THEN** 2 `Omni` dice are generated
- **WHEN** `Lotus Flower Crisp` (`333003`) is played on a character
- **THEN** the character gains `IsFullThisRound = true` and a shield/reduction status
- **WHEN** `Elemental Resonance: Woven Flames` (`331301`) is played
- **THEN** the player gains 1 `Pyro` die
- **WHEN** `Leave It to Me!` (`332006`) or `Changing Shifts` (`332002`) is played
- **THEN** the next switch becomes a Fast Action or costs 1 fewer die respectively
