# Tasks

## 1. Transcript Serializer & External Replay Adapter Seam

- [x] 1.1 Implement `MatchTranscriptMetadata`, `MatchTranscriptDocument`, and `MatchTranscriptSerializer` (`FromEngine`, `Serialize`, `Deserialize`, `SchemaVersion = 1`) in `src/GitcgEngine/Serialization/`
- [x] 1.2 Implement `IExternalReplayAdapter` and `ExternalReplayAdapterRegistry` in `src/GitcgEngine/Adapters/`

## 2. Compact Notation & Bilingual Event Formatter

- [x] 2.1 Implement `CompactNotationFormatter` (`Format` and `TryParse` baseline with `ParsedCompactNotation`) in `src/GitcgEngine/Serialization/CompactNotationFormatter.cs`
- [x] 2.2 Implement `ICardNameResolver`, `RegistryCardNameResolver`, and `MatchEventFormatter` (`en-us` / `vi-vn`) in `src/GitcgEngine/Serialization/MatchEventFormatter.cs`

## 3. Tests, Golden Replays & Verification

- [x] 3.1 Add `CompactNotationTests` in `tests/GitcgEngine.Tests/` covering transcript round-trip, language-neutral notation invariance, `TryParse` validation, EN/VI formatting, and `ExternalReplayAdapterRegistry`
- [x] 3.2 Add `GoldenReplayTests` with multi-round `MvpCurrentPack` replays (Simulated + External with unknown card reveal, elemental reactions, staples, and `PendingChoice`) asserting exact state, event count, and Compact Notation snapshot
- [x] 3.3 Run `dotnet test --project tests/GitcgEngine.Tests/GitcgEngine.Tests.csproj --configuration Release` and verify all tests pass
- [x] 3.4 Run `dotnet build GitcgNetCord.slnx --configuration Release --no-restore` and `dotnet test --solution GitcgNetCord.slnx --configuration Release --no-build` and verify full solution builds cleanly with zero warnings/errors and all tests pass
- [x] 3.5 Confirm `GitcgEngine` still has zero external NuGet/project dependencies and `MatchTracker`/`InternalApi` exclude `GitcgEngine.dll`

## Workflow follow-up

- Push `feat/match-recorder-phase-4` and open a stacked PR targeting `--base feat/match-recorder-phase-3`.
- Proceed to Phase 5 (`MatchRecorderDbContext` isolated schema `match_recorder` in `MainApp`, `IGameVersionProvider`, `MatchRecordService`, per-circuit `OperatorToken` auth).
