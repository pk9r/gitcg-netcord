## ADDED Requirements

### Requirement: Feature-Flag Gating and Container Isolation
Match Recorder UI routes and export endpoints MUST be gated behind `MatchRecorder:Enabled` (default `false`), `MainApp/Dockerfile` MUST copy `src/GitcgEngine/GitcgEngine.csproj` before restore, and `MatchTracker`/`InternalApi` MUST remain decoupled from `GitcgEngine.dll`.

#### Scenario: Disabled feature flag blocks export endpoint
- **WHEN** `MainApp` starts with `MatchRecorder:Enabled = false`
- **THEN** `GET /api/matches/{id}/export` is not mapped (returns 404) and recorder pages display a clean disabled notice without accessing `MatchRecorderDbContext`

### Requirement: Scoped Hoyolab Web Auth Rate Limiting
The strict `hoyolab-web-auth` rate limit (20 requests/min/IP) MUST apply to `/auth/hoyolab` requests and MUST NOT throttle `/matches/*` interactive pages.

#### Scenario: Recorder routes are not throttled by auth limiter
- **WHEN** more than 20 requests hit `/matches` from one IP within one minute while `/auth/hoyolab` remains limited
- **THEN** `/auth/hoyolab` enforces the 20/min/IP cap (`429`) while `/matches` is unaffected

### Requirement: Transcript Mapping and Export Endpoint
The application MUST map `MatchTranscriptDocument` cleanly to normalized `MatchRecord` + `MatchRecordEvent[]` rows (including `PrimaryCardId`, `ReactionType`, `DamageAmount`, and `PayloadJson`) and export saved records as JSON or canonical Compact Notation.

#### Scenario: Mapping preserves indexed query fields and events
- **WHEN** a transcript containing damage and elemental reaction events is mapped via `MatchRecordMapper.ToEntities(...)`
- **THEN** `PrimaryCardId`, `ReactionType`, `TargetCharacterCardId`, `DamageAmount`, and ordered `Sequence` values are populated accurately

#### Scenario: Export endpoint supports JSON and Compact Notation formats
- **WHEN** `GET /api/matches/{id}/export?format=notation` or `format=json` is called with `MatchRecorder:Enabled = true`
- **THEN** the response returns `text/plain` notation or `application/json` transcript with an attachment filename

### Requirement: Unified Deck Import (Sharing Code and Image Scan)
The setup workflow MUST support importing player decks from both a 68-character HoYoLAB Sharing Code and an uploaded deck screenshot (reusing `GitcgSkia` `IDeckImageScannerService`), exposing any `FlaggedSlots` for manual review.

#### Scenario: Image scan delegates to GitcgSkia scanner and surfaces flagged slots
- **WHEN** an operator uploads a deck image to `MatchDeckImportService.ImportFromImageAsync(...)`
- **THEN** the service invokes `IDeckImageScannerService.ScanAsync(...)` and returns role IDs, action IDs, and flagged slots requiring review

### Requirement: Bilingual EN/VI Quick-Log Console and Local Draft Autosave
The Blazor Quick-Log UI MUST support switching labels and readable event logs between `en-us` and `vi-vn` while keeping Compact Notation canonical English, and MUST persist local draft commands to browser `localStorage` via a collocated ES module to survive SignalR disconnects/reloads.

#### Scenario: Localization switches UI and descriptions without changing notation
- **WHEN** `MatchRecorderLocalization` formats UI strings and `MatchEvent` logs for `en-us` vs `vi-vn`
- **THEN** headings/labels and event descriptions change language while Compact Notation remains byte-identical English

#### Scenario: Saved match replays read-only without operator token
- **WHEN** a user opens `/matches/{id}` without unlocking `OperatorToken`
- **THEN** the page allows stepping through the replay, toggling EN/VI, and downloading JSON/notation without allowing server edits
