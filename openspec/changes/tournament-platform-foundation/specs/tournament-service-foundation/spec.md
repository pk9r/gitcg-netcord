## ADDED Requirements

### Requirement: Standalone tournament service and database isolation
The system SHALL host tournament functionality in an independent `GitcgNetCord.Tournament` project using its own Discord bot token, its own Blazor Interactive Server web pipeline, and its own `TournamentDbContext` connected to a dedicated PostgreSQL database (`gitcg_tournament_db`) with no cross-database foreign keys to `AppDbContext`.

#### Scenario: MainApp boots without tournament configuration
- **WHEN** `EnableTournamentService` is false or tournament database/bot-token settings are omitted
- **THEN** `AppHost` skips the `tournament` resource and `MainApp`, `MatchTracker`, and `InternalApi` start and pass health checks normally.

#### Scenario: Tournament database uses CLI-only migrations
- **WHEN** `GitcgNetCord.Tournament` starts up against a fresh or pending-migration database
- **THEN** application startup does NOT run `Database.Migrate()`, `Database.EnsureCreated()`, or DDL; schema changes are applied exclusively via `dotnet ef` with explicit `--project` and `--startup-project` flags.

#### Scenario: Redis key namespace isolation
- **WHEN** `GitcgNetCord.Tournament` stores tokens, cache entries, or pub-sub messages in the shared Redis instance
- **THEN** every key and channel is prefixed with `gitcg:tournament:` so it cannot collide with `MainApp` or `MatchTracker` keys.

### Requirement: Import externally provisioned Discord environment
The system SHALL support importing pre-created Discord guild, role, category, and channel IDs (provisioned externally via Discord REST API scripts/agents) along with tournament/stage definitions through a validated, idempotent JSON/CLI import or authorized admin bot command.

#### Scenario: Idempotent JSON/CLI import
- **WHEN** an operator imports a valid tournament manifest referencing existing Discord guild/role/category/channel IDs
- **THEN** the system validates schema and required IDs, creates or updates the tournament and stage records idempotently in `TournamentDbContext`, and prints a concise summary without exposing secrets.

#### Scenario: Unauthorized guild user attempts environment import
- **WHEN** a user without guild administrator / configured tournament-admin role executes an import or tournament configuration command
- **THEN** the bot rejects the command ephemerally in Vietnamese and makes no database changes.

### Requirement: Flexible match room provisioning and dual launch modes
The system SHALL allow each tournament to configure its match room type (`PrivateThread`, `PublicThread`, or `TextChannel`), support both bulk round launch (`Start Round`) and single-match launch, and restrict sensitive commands to guild context and authorized roles.

#### Scenario: Bulk Start Round creates rooms for all pending matches
- **WHEN** an authorized admin triggers `Start Round` for a stage round
- **THEN** the bot creates the configured room type for every unlaunched match in that round, pings the two linked players and referee role, and posts initial match instructions in Vietnamese.

#### Scenario: Single-match launch for featured stream match
- **WHEN** an authorized admin launches one specific match (e.g., Play-in or Play-off broadcast match)
- **THEN** the bot creates the match room for only that match without affecting other matches in the round.

#### Scenario: Execution outside a guild
- **WHEN** a user invokes tournament administration or match-room commands inside direct messages
- **THEN** Discord / the bot rejects execution because those commands are restricted to guild contexts.

### Requirement: Two-step tournament archive and cleanup lifecycle
The system SHALL implement a two-step cleanup policy separating completed matches from tournament archival, preserving historical records in `TournamentDbContext` while allowing hard deletion only for `Draft` or `DryRun` tournaments.

#### Scenario: Step 1 - Completed match cleanup
- **WHEN** a match is confirmed complete (by both players or referee override)
- **THEN** the bot locks and archives its thread (or marks the text channel completed/read-only) while keeping match results and audit history in PostgreSQL.

#### Scenario: Step 2 - Tournament archival
- **WHEN** an authorized admin invokes `/tournament archive` (or the Producer archive action)
- **THEN** the system posts a transcript summary log to the configured organizer log channel, schedules text channel deletion after the configured grace period, schedules Producer/Caster/VDO.Ninja token revocation after 24 hours, and transitions the tournament status to `Archived` without hard-deleting historical match data.

#### Scenario: Hard delete rejected for active or archived live tournaments
- **WHEN** an admin requests hard deletion of a tournament whose status is `Active`, `Completed`, or `Archived` (non-`DryRun`)
- **THEN** the system refuses hard deletion with a clear error unless it is a `Draft` or `DryRun` event.

### Requirement: On-demand HoYoLAB post-match verification
The system SHALL support optional on-demand post-match result verification via `HoyolabHttpClientService.GetGcgBasicInfoAsync` for players with linked Genshin UID and region, treating mismatches or hidden histories as advisory warnings for referees rather than hard blockers.

#### Scenario: Public match history matches reported result
- **WHEN** a referee or player clicks verify on a match and at least one player's public HoYoLAB history contains a recent matching `Teammate Invitation` lineup/result
- **THEN** the bot reports a verification match summary in Vietnamese inside the match room.

#### Scenario: Hidden match history or API error
- **WHEN** HoYoLAB returns hidden/empty match history or a transient HTTP error
- **THEN** the bot reports an advisory notice without blocking manual confirmation or referee resolution.
