## ADDED Requirements

### Requirement: Multi-stage tournament model with Battlefy read-only sync
The system SHALL model each tournament with one or more `Stage` records (e.g., feeder brackets and playoffs) where each stage may reference a Battlefy tournament/stage URL or ID for read-only synchronization of participants, stages, and matches.

#### Scenario: Preview before committing Battlefy import
- **WHEN** an authorized admin triggers a Battlefy sync for a stage URL
- **THEN** the system fetches public Battlefy JSON payloads (cached briefly in Redis under `gitcg:tournament:battlefy:*`), displays a diff preview of participants/matches/changes, and commits updates to `TournamentDbContext` only after explicit confirmation.

#### Scenario: Battlefy unofficial endpoint failure or schema change
- **WHEN** Battlefy returns HTTP 4xx/5xx, WAF/rate-limit errors, or an unexpected JSON shape
- **THEN** the sync fails gracefully without corrupting existing database records, logs structured diagnostics, and surfaces a Vietnamese message allowing manual/JSON fallback import.

#### Scenario: Manual Battlefy score update reminder
- **WHEN** a match synced from Battlefy is finalized inside the tournament bot
- **THEN** the system posts a reminder for referees in the organizer channel (and/or Producer Panel) showing the final score and a direct link to the Battlefy match so scores can be updated manually on Battlefy.

### Requirement: Hybrid player identity linking
The system SHALL link external Battlefy participants to Discord User IDs, Genshin UIDs, and server regions using a hybrid workflow combining automatic username matching, player self-linking, and admin overrides.

#### Scenario: Auto-match by Discord username custom field
- **WHEN** imported Battlefy participant data includes a Discord username field matching a known guild member
- **THEN** the importer suggests or applies the mapping and records `IdentitySource = BattlefyAutoMatch`.

#### Scenario: Player self-link command
- **WHEN** a guild member executes `/tournament link` selecting their unlinked Battlefy participant entry and providing a valid Genshin UID and region
- **THEN** the system records the pending or verified link (preventing claiming an already admin-locked entry owned by another Discord user) and confirms ephemerally in Vietnamese.

#### Scenario: Admin override for mismatched or missing identity
- **WHEN** an authorized tournament admin overrides a participant's Discord ID or Genshin UID/region
- **THEN** the system updates the scalar identity fields, marks the mapping as admin-locked, and logs the change.

#### Scenario: Non-admin attempts to override another player's link
- **WHEN** a regular player attempts to invoke admin identity override or link an entry already locked to another user
- **THEN** the bot rejects the request ephemerally in Vietnamese.
