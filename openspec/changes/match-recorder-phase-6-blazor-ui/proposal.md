# Proposal

## Why

Phases 1–5 completed `GitcgEngine` (foundation, combat/reactions, hybrid 4-deck card pack, transcript JSON serializer, Compact Notation, EN/VI event formatter, adapter seam) and isolated `match_recorder` persistence with per-circuit operator token auth. Phase 6 delivers the final MVP vertical slice: wiring `GitcgEngine` into `MainApp` (including `MainApp/Dockerfile`), scoping the `hoyolab-web-auth` rate limiter, adding the export endpoint, deck import (Sharing Code + `GitcgSkia` image scanner), EN/VI localization, browser `localStorage` draft autosave, and the **Compact Quick-Log Blazor FluentUI 5.2 UI** gated behind `MatchRecorder:Enabled`.

## What Changes

- Reference `src/GitcgEngine/GitcgEngine.csproj` from `src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj` and add `COPY ["src/GitcgEngine/GitcgEngine.csproj", "src/GitcgEngine/"]` to `src/GitcgNetCord.MainApp/Dockerfile`.
- Scope the `hoyolab-web-auth` rate limiter policy in `Extensions.cs` to `/auth/hoyolab` paths so interactive `/matches/*` navigation is never throttled at 20 req/min/IP.
- Add `MatchRecorder` application services in `src/GitcgNetCord.MainApp/Infrastructure/MatchRecorder/`:
  - `MatchDeckImportService` (Sharing Code via `HoyolabDecoder` + deck image scan via `IDeckImageScannerService` / `GitcgSkia` #102 with `FlaggedSlots`).
  - `MatchRecorderLocalization` (`en-us` / `vi-vn` UI strings + `HoyolabCardNameResolver` using cached HoYoLAB role/action metadata with fallback to `CardDefinitionRegistry`).
  - `MatchRecordMapper` (`MatchTranscriptDocument` ↔ `MatchRecord` + `MatchRecordEvent[]`).
  - `MatchDraftState` (scoped circuit handoff from `/matches/new` → `/matches/record`).
  - `MatchDraftStorageInterop` + collocated `wwwroot/js/match-recorder-storage.js` (or `.razor.js`) for safe `localStorage` draft autosave/restore/clear.
- Add export endpoint `GET /api/matches/{id:guid}/export?format=json|notation` mapped only when `MatchRecorder:Enabled` is `true`.
- Add FluentUI 5.2 Blazor components & pages (all gated behind `MatchRecorder:Enabled`):
  - Components: `LanguageToggle`, `DeckImportPanel`, `PlayerStateTable`, `QuickActionBar`, `MatchEventLogPanel`, `OperatorTokenPanel`.
  - Pages: `/matches` (`MatchList`), `/matches/new` (`MatchNew`), `/matches/record` & `/matches/{Id:guid}/record` (`MatchRecorder`), `/matches/{Id:guid}` (`MatchReplay`).
- Add `MatchRecordMapperAndLocalizationTests` and `MatchRecorderFeatureFlagTests` in `tests/GitcgNetCord.MainApp.Tests/MatchRecorder/`.

## Capabilities

### New Capabilities
- `match-recorder-ui`: Bilingual EN/VI Compact Quick-Log Blazor UI, Sharing Code & `GitcgSkia` deck image import, `localStorage` draft autosave, JSON/Compact Notation export endpoint, read-only replay viewer, and `/auth/hoyolab`-scoped rate limiting gated behind `MatchRecorder:Enabled`.

### Modified Capabilities
- None.

## Impact

- **Modified files**: `src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj`, `src/GitcgNetCord.MainApp/Dockerfile`, `src/GitcgNetCord.MainApp/Extensions/Extensions.cs`, `src/GitcgNetCord.MainApp/Program.cs`.
- **New files**: `Infrastructure/MatchRecorder/*`, `Components/Matches/*`, `Components/Pages/Matches/*`, `tests/GitcgNetCord.MainApp.Tests/MatchRecorder/*`.
- **Unchanged**: `GitcgNetCord.Core`, `GitcgNetCord.MatchTracker`, `GitcgNetCord.InternalApi`, `AppDbContext`, `AppDbContextModelSnapshot.cs`.
