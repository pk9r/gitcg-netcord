# Tasks

## 1. Hybrid Card Metadata Models & Registry

- [x] 1.1 Add `<EmbeddedResource Include="Cards\Data\**\*.json" />` to `src/GitcgEngine/GitcgEngine.csproj`
- [x] 1.2 Implement `RoleCardDefinition`, `SkillDefinition`, `ActionCardDefinition`, `RoleMetadataPack`, and `ActionMetadataPack` in `src/GitcgEngine/Cards/CardDefinitions.cs`
- [x] 1.3 Implement `CardMetadataLoader` in `src/GitcgEngine/Cards/CardMetadataLoader.cs` loading embedded JSON packs via `EngineJsonDefaults.Options`
- [x] 1.4 Implement `CardDefinitionRegistry` (implementing `IMatchRuleProvider`, keyed by `(GameVersion, CardId)`) in `src/GitcgEngine/Cards/CardDefinitionRegistry.cs`

## 2. Fluent C# Rule Handler Primitives

- [x] 2.1 Implement `IRoleRuleHandler` and `IActionCardRuleHandler` in `src/GitcgEngine/Cards/Handlers/ICardRuleHandler.cs`
- [x] 2.2 Implement `RuleContextExtensions` (`DealDamage`, `ApplyElement`, `AddSummon`, `AddSupport`, `AddTeamStatus`, `AddCharacterStatus`, `DrawCards`, `GenerateDice`, `Heal`, `GainEnergy`, `ForceSwitch`, `PrepareSkill`, `PromptChoice`) in `src/GitcgEngine/Cards/Handlers/RuleContextExtensions.cs`

## 3. Versioned JSON Metadata & MVP 4-Deck Pack

- [x] 3.1 Generate `src/GitcgEngine/Cards/Data/current/roles.json` (12 unique characters) and `src/GitcgEngine/Cards/Data/current/actions.json` (50 unique action cards) using exact HoYoLAB metadata (`ItemId`, `Name`, `Element`, `MaxHp`, `MaxEnergy`, `CardType`, `Cost`, `Tags`, `IsEffectVerified`)
- [x] 3.2 Implement `MvpCurrentPack` in `src/GitcgEngine/Cards/Packs/MvpCurrentPack.cs` registering C# skill/card handlers and triggers for all 12 characters and 50 action cards

## 4. Tests & Verification

- [x] 4.1 Add `MvpCardHandlersTests` in `tests/GitcgEngine.Tests/` verifying embedded JSON loading, 12+50 full MVP deck coverage, HoYoLAB metadata accuracy, Fluent primitives, end-to-end `MatchEngine` staple/character execution, and `IsEffectVerified` transparency
- [x] 4.2 Run `dotnet test --project tests/GitcgEngine.Tests/GitcgEngine.Tests.csproj --configuration Release` and verify all Phase 1–3 tests pass
- [x] 4.3 Run `dotnet build GitcgNetCord.slnx --configuration Release --no-restore` and `dotnet test --solution GitcgNetCord.slnx --configuration Release --no-build` and verify full solution builds cleanly with zero warnings/errors and all tests pass
- [x] 4.4 Confirm `GitcgEngine` still has zero external NuGet/project dependencies and `MatchTracker`/`InternalApi` exclude `GitcgEngine.dll`

## Workflow follow-up

- Push `feat/match-recorder-phase-3` and open a stacked PR targeting `--base feat/match-recorder-phase-2` (retarget once #118 and #119 merge into `feat/match-recorder`).
- After merge, continue to Phase 4 (`CompactNotationFormatter`, `MatchTranscriptSerializer`, EN/VI `MatchEventFormatter`, `IExternalReplayAdapter`, Golden Replays).
