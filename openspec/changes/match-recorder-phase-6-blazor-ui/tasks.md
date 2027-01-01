# Tasks

## 1. Project Wiring, Dockerfile & Rate Limiter Scoping

- [x] 1.1 Add `<ProjectReference Include="..\GitcgEngine\GitcgEngine.csproj" />` to `src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj`
- [x] 1.2 Add `COPY ["src/GitcgEngine/GitcgEngine.csproj", "src/GitcgEngine/"]` before `dotnet restore` in `src/GitcgNetCord.MainApp/Dockerfile`
- [x] 1.3 Scope `hoyolab-web-auth` rate limiter in `src/GitcgNetCord.MainApp/Extensions/Extensions.cs` to `/auth/hoyolab` so `/matches/*` is not throttled

## 2. Application Services & Export Endpoint

- [x] 2.1 Implement `MatchRecordMapper` (`MatchTranscriptDocument` ↔ `MatchRecord` + `MatchRecordEvent[]`) in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/MatchRecordMapper.cs`
- [x] 2.2 Implement `MatchDeckImportService` (Sharing Code via `HoyolabDecoder` + image scan via `IDeckImageScannerService` / `GitcgSkia`) in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/MatchDeckImportService.cs`
- [x] 2.3 Implement `MatchRecorderLocalization` (`en-us` / `vi-vn` UI strings + `HoyolabCardNameResolver`) in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/MatchRecorderLocalization.cs`
- [x] 2.4 Implement `MatchDraftState` and `MatchDraftStorageInterop` (for collocated `MatchRecorder.razor.js` `localStorage` autosave) in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/`
- [x] 2.5 Register `CardDefinitionRegistry` (from `MvpCurrentPack.CreateRegistry()`), services, and map `GET /api/matches/{id:guid}/export?format=json|notation` behind `MatchRecorder:Enabled` in `Extensions.cs` and `Program.cs`

## 3. Blazor Quick-Log Components & Pages

- [x] 3.1 Build reusable components in `src/GitcgNetCord.MainApp/Components/Matches/` (`LanguageToggle`, `DeckImportPanel`, `PlayerStateTable`, `QuickActionBar`, `MatchEventLogPanel`, `OperatorTokenPanel`)
- [x] 3.2 Build pages in `src/GitcgNetCord.MainApp/Components/Pages/Matches/` (`MatchList` `/matches`, `MatchNew` `/matches/new`, `MatchRecorder` `/matches/record` & `/matches/{Id:guid}/record` with collocated `MatchRecorder.razor.js`, `MatchReplay` `/matches/{Id:guid}`)

## 4. Tests & Verification

- [x] 4.1 Add `MatchRecordMapperAndLocalizationTests` and `MatchRecorderFeatureFlagTests` in `tests/GitcgNetCord.MainApp.Tests/MatchRecorder/`
- [x] 4.2 Run `dotnet build GitcgNetCord.slnx --configuration Release --no-restore` and `dotnet test --solution GitcgNetCord.slnx --configuration Release --no-build` and verify zero warnings/errors and all tests pass
- [x] 4.3 Verify `GitcgEngine.dll` is excluded from `MatchTracker` and `InternalApi` outputs and present in `MainApp` output

## Workflow follow-up

- Push `feat/match-recorder-phase-6` and open a stacked PR targeting `--base feat/match-recorder-phase-5`.
- Once PRs #118–#123 merge into `feat/match-recorder`, run final `git merge origin/dev`, verify CI `docker-smoke`, and open the final MVP PR into `dev` (with `MatchRecorder:Enabled = false` by default).
