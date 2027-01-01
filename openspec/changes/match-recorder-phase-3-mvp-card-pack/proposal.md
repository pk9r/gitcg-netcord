# Proposal

## Why

Phase 1 and Phase 2 delivered the pure `GitcgEngine` foundation, combat pipeline, elemental reactions, `TriggerBus`, board caps, and full Roll/Action/End phase loop with an `IMatchRuleProvider` seam. Phase 3 implements the **hybrid card definition system** (versioned embedded JSON metadata linked by HoYoLAB `ItemId` + type-safe C# Fluent rule handlers) and registers all **12 unique characters and 50 unique action cards** across the 4 selected MVP meta decks from Issue #110 so real tournament matches can be simulated and recorded end-to-end.

## What Changes

- Add `<EmbeddedResource Include="Cards\Data\**\*.json" />` to `src/GitcgEngine/GitcgEngine.csproj`.
- Implement hybrid card metadata models & loader in `src/GitcgEngine/Cards/`:
  - `RoleCardDefinition`, `SkillDefinition`, `ActionCardDefinition`, `CardMetadataPack`.
  - `CardMetadataLoader` loading embedded JSON packs per `gameVersion` using `EngineJsonDefaults.Options`.
  - `CardDefinitionRegistry` implementing `IMatchRuleProvider`, keyed by `(GameVersion, CardId)` with support for multiple versions and dynamic fallback checks.
- Implement Fluent C# rule handler interfaces and primitives in `src/GitcgEngine/Cards/Handlers/`:
  - `ICardRuleHandler` (`IRoleRuleHandler`, `IActionCardRuleHandler`).
  - `RuleContextExtensions` (`DealDamage`, `ApplyElement`, `AddSummon`, `AddSupport`, `AddTeamStatus`, `AddCharacterStatus`, `DrawCards`, `GenerateDice`, `Heal`, `GainEnergy`, `ForceSwitch`, `PrepareSkill`, `PromptChoice`).
- Author versioned embedded JSON metadata generated from the live HoYoLAB snapshot for all 4 MVP sharing codes:
  - `src/GitcgEngine/Cards/Data/current/roles.json` (12 unique characters with exact HoYoLAB `ItemId`, `Name`, `Element`, `MaxHp`, `MaxEnergy`).
  - `src/GitcgEngine/Cards/Data/current/actions.json` (50 unique action cards with exact HoYoLAB `ItemId`, `Name`, `CardType`, `Cost`, `EnergyCost`, `Tags`).
  - Explicit `isEffectVerified` flag distinguishing exact classic/verified rules from newer-patch baseline handlers awaiting live in-game balance audit.
- Implement `MvpCurrentPack` registering C# skill/card handlers and triggers for all 12 characters and 50 action cards.
- Add `tests/GitcgEngine.Tests/MvpCardHandlersTests.cs` validating JSON loading, full 12+50 coverage against the 4 MVP deck IDs, Fluent primitives, and end-to-end `MatchEngine` execution with `MvpCurrentPack`.

## Capabilities

### New Capabilities
- `gitcg-card-definitions`: Hybrid versioned card metadata registry (`(GameVersion, CardId)`), embedded JSON loader, Fluent C# rule handler primitives, and MVP 4-deck meta card pack (12 characters, 50 action cards).

### Modified Capabilities
- None.

## Impact

- **Modified project**: `src/GitcgEngine` (new `Cards/` namespace, embedded JSON resources).
- **Modified test project**: `tests/GitcgEngine.Tests` (new `MvpCardHandlersTests.cs`).
- **Infrastructure impact**: None (zero DB, Aspire, Docker, Discord, or UI changes).
- **License**: Strictly clean-room C# and JSON authored from official HoYoLAB metadata and published game mechanics; no files copied from `piovium/genius-invokation` (AGPL-3.0).
- **Stacked branch note**: Branched from `feat/match-recorder-phase-2` (PR #119, stacked on PR #118).
