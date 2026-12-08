# card-periodic-stats Specification

## Purpose

Enables tracking and displaying Genius Invokation TCG card statistics over specific time intervals, including game versions and user-created snapshot milestones.

## Requirements

### Requirement: Periodic snapshot capture for game versions
The system SHALL maintain a catalog of game versions and automatically capture a single shared card statistics snapshot per linked game UID upon each version's release, regardless of whether any linked account is active, using another linked account's credentials for that UID as fallback if a request fails.

#### Scenario: Scheduled version release snapshot
- **WHEN** the current time reaches or exceeds a game version's release date and that version has not been snapshotted
- **THEN** the system fetches card statistics once per unique game UID across all linked accounts with valid credentials (regardless of active status) with rate limiting and saves a shared version snapshot owned by that game UID tagged with the version number without duplicating rows for multiple links

#### Scenario: Credential fallback when multiple Discord users link the same game UID
- **GIVEN** two Discord users have linked the same game UID with valid credentials and the first link's request fails
- **WHEN** the version snapshot job processes that game UID
- **THEN** the system attempts the remaining linked credentials for that game UID before recording a failure for that UID

#### Scenario: Account failure resilience during batch capture
- **WHEN** fetching stats for an individual game UID fails across all linked credentials due to expired tokens, network errors, or API rate limits
- **THEN** the system logs the failure and continues processing remaining game UIDs without aborting the batch

### Requirement: Periodic daily snapshot capture for opt-in accounts
The system SHALL periodically capture shared daily snapshots (`daily-yyyyMMdd`) per game UID for all linked accounts with daily snapshots enabled (active or non-active), timed by server reset, skipping persistence when total games match the latest prior system snapshot for that game UID while updating each opted-in link's check date.

#### Scenario: Scheduled daily snapshot capture after server reset
- **WHEN** the current time passes the game server reset time (04:00 AM server time) for a linked account with daily snapshots enabled (active or non-active), the server date has not yet been checked for that link, and either the game UID has no prior system snapshot or fetched total games differ from the latest prior system snapshot
- **THEN** the system fetches card statistics, persists a shared snapshot tagged as Daily owned by that game UID named `daily-yyyyMMdd`, and records the current server date as checked on that link

#### Scenario: Scheduled daily snapshot capture for non-active opted-in account
- **GIVEN** a Discord user has linked multiple accounts and enabled daily snapshots on an account that is not currently active
- **WHEN** the current time passes that account's game server reset time (04:00 AM server time), the server date has not yet been checked for that link, and fetched total games differ from the latest prior system snapshot for that game UID
- **THEN** the system persists a shared `daily-yyyyMMdd` snapshot owned by that game UID and records the current server date as checked on that non-active link

#### Scenario: Shared daily snapshot deduplication across multiple links to the same game UID
- **GIVEN** two Discord users have linked the same game UID and both opted into daily snapshots
- **WHEN** the daily snapshot check runs for that server date
- **THEN** the system fetches card statistics and persists at most one shared `daily-yyyyMMdd` snapshot for that game UID (falling back to another link's credentials if one fails) while recording the server date as checked on every opted-in link

#### Scenario: Skip persisting unchanged daily snapshot
- **WHEN** the current time passes the game server reset time (04:00 AM server time) for a linked account with daily snapshots enabled, the server date has not yet been checked, and the game UID already has a prior daily or version snapshot whose total games equal the fetched total games (ignoring any user custom snapshots)
- **THEN** the system skips creating a new `daily-yyyyMMdd` snapshot record while still recording the current server date as checked

#### Scenario: Skip duplicate daily capture
- **WHEN** a linked account has already been checked for the current server date and no force update is requested
- **THEN** the system skips polling HoYoLAB for that link on that date

### Requirement: User daily snapshot configuration
The system SHALL allow users to enable or disable automatic daily snapshot capture via `/card-snapshot daily` for any linked account specified by an optional `account` UID parameter (with autocomplete), defaulting to the user's active account when omitted, and rejecting unknown or unowned UIDs.

#### Scenario: User enables daily snapshots
- **WHEN** a user executes `/card-snapshot daily enabled:True` without specifying `account` while having an active Hoyolab account
- **THEN** the system enables daily snapshot capture for the active account and confirms with an English success message

#### Scenario: User disables daily snapshots
- **WHEN** a user executes `/card-snapshot daily enabled:False` without specifying `account` while having an active Hoyolab account
- **THEN** the system disables daily snapshot capture for the active account and confirms with an English success message

#### Scenario: User configures daily snapshots for a non-active linked account
- **WHEN** a user executes `/card-snapshot daily enabled:True account:<uid>` specifying a non-active linked account they own
- **THEN** the system enables daily snapshot capture for that specified account without changing their active account and confirms with an English success message

#### Scenario: Rejection for unknown or unowned account UID
- **WHEN** a user executes `/card-snapshot daily` specifying an `account` UID that does not exist or belongs to a different Discord user
- **THEN** the system rejects the request with an English error message without modifying any account settings

### Requirement: User custom card snapshots
The system SHALL scope user-created custom snapshots to the creating Discord user and target game UID (surviving account unlinking and re-linking), SHALL prevent custom snapshots from overwriting or colliding with existing system snapshots for that game UID, and SHALL restrict listing and deletion of custom snapshots to their creator.

#### Scenario: User creates custom snapshot
- **WHEN** a user executes `/card-snapshot save` with a valid custom name that does not match an existing daily or game-version snapshot for their active game UID
- **THEN** the system retrieves the game UID's current Hoyolab card stats and persists the custom snapshot scoped to that game UID and the creating Discord user

#### Scenario: Rejection when custom snapshot name collides with system snapshot
- **GIVEN** a game UID already has a daily or game-version snapshot with a given name (case-insensitive)
- **WHEN** a user attempts to save a custom snapshot with that same name for that game UID
- **THEN** the system rejects the save with an English error message stating that the name conflicts with an existing system snapshot

#### Scenario: User lists snapshots
- **WHEN** a user executes `/card-snapshot list`
- **THEN** the system displays shared version snapshots and only the invoking user's own custom snapshots for their active game UID with creation dates and displays the count of shared daily snapshots in the footer

#### Scenario: Custom snapshots are isolated per Discord user on shared game UIDs
- **GIVEN** Discord User A and Discord User B have both linked the same game UID and User A saved a custom snapshot
- **WHEN** User B executes `/card-snapshot list`, `/card-snapshot delete`, or queries autocomplete for that game UID
- **THEN** User B sees shared daily and game-version snapshots for that game UID alongside only User B's own custom snapshots, and cannot delete User A's custom snapshot

#### Scenario: Snapshots survive unlinking and re-linking a game UID
- **GIVEN** a Discord user unlinks a HoYoLAB account and later re-links the same game UID
- **WHEN** the user lists snapshots or queries `/card` for that game UID
- **THEN** all prior daily, game-version, and that user's custom snapshots for that game UID remain available

#### Scenario: User deletes custom snapshot
- **WHEN** a user executes `/card-snapshot delete` with a valid custom snapshot name they created for their active game UID
- **THEN** the system removes that custom snapshot from the database and confirms deletion

#### Scenario: User attempts to delete non-custom snapshot
- **WHEN** a user executes `/card-snapshot delete` with a daily or game version snapshot name
- **THEN** the system rejects the deletion with an error message stating that only custom snapshots can be deleted

### Requirement: Time-range statistics display in card command
The system SHALL calculate and display delta card statistics for `version`, `from`, or `to` ranges in `/card` by resolving shared daily/version snapshots for the active game UID and custom snapshots created by the invoking Discord user for that game UID, rendering all text in English with culture-invariant percentages (`75.00%`).

#### Scenario: View statistics for a single game version
- **WHEN** a user runs `/card` with `version: "4.7"` and omits `format`
- **THEN** the system retrieves the shared snapshot for their active game UID at version 4.7 as start and version 4.8 as end, computes the difference in use counts and wins, and sends the Dashboard PNG image attachment in English

#### Scenario: View statistics from a snapshot to current time
- **WHEN** a user runs `/card` with `from: "5.6"` and no `to` parameter
- **THEN** the system uses the accessible version 5.6 snapshot for their active game UID as start and live Hoyolab data as end, computing delta statistics to the present and rendering the statistics output in English using the selected format

#### Scenario: View statistics using shared system snapshot across re-link or another link
- **GIVEN** a game UID has a recorded version or daily snapshot created before the user linked or re-linked that UID
- **WHEN** the user runs `/card` referencing that `version` or `from` snapshot
- **THEN** the system resolves the shared snapshot for that game UID, computes delta statistics, and renders the result in English using the selected format

#### Scenario: No matches played in selected period
- **WHEN** a user requests a period during which no matches were played (delta games equals zero)
- **THEN** the system displays an English embed informing the user that no matches were recorded in that timeframe ("No matches were recorded during this period.") regardless of the selected `format`

#### Scenario: Missing start snapshot for account
- **WHEN** a user requests a period for which their active game UID has no accessible start snapshot
- **THEN** the system responds with an English error embed indicating no snapshot exists ("Data Not Found") and suggests the earliest available snapshot

#### Scenario: Culture-invariant win-rate percentage formatting in periodic statistics embeds
- **GIVEN** the application runs under a host culture where standard percent formatting inserts whitespace before `%`
- **WHEN** the `/card` command formats overall win rate and character best/lowest win rates for either image or embed output
- **THEN** the system SHALL render percentages with two decimal places, `.` as the decimal separator, and no space before `%` (for example, `75.00%`)

### Requirement: Snapshot autocomplete support
The system SHALL provide English autocomplete suggestions in `/card` and `/card-snapshot delete` including game versions, shared daily snapshots (when explicitly queried in `/card`), and only the invoking user's custom snapshots for their active game UID.

#### Scenario: Autocomplete suggestions for range parameters
- **WHEN** a user focuses or types into the `from`, `to`, or `version` parameters in `/card`
- **THEN** the system returns matching game versions (labeled `Version <X.Y>`), the invoking user's custom snapshot names for their active game UID, and the "Present (Live)" option where applicable

#### Scenario: Autocomplete suggestions exclude other users' custom snapshots
- **GIVEN** two Discord users have linked the same game UID and each saved distinct custom snapshots
- **WHEN** one user focuses `from`, `to`, or `name` autocomplete parameters
- **THEN** the system suggests matching game versions and only that user's own custom snapshots for that game UID

#### Scenario: Smart filter for daily snapshots in autocomplete
- **WHEN** a user types a query matching "daily" or date patterns into `from` or `to` parameters
- **THEN** the system includes matching daily snapshots for their active game UID in autocomplete suggestions, but excludes them when the input is empty or does not match daily patterns

### Requirement: Selectable output format and parameter bounds in card command
The system SHALL expose a `format` parameter on the `/card` command supporting `img-dashboard` (default), `img-charts`, and `embed`, and SHALL bound ranking counts (`top_win_rate_count` and `top_use_count`) to safe rendering limits for image outputs while honoring Discord context rules (`Guild`, `BotDMChannel`, `DMChannel`).

#### Scenario: Default Dashboard image output
- **WHEN** a user with an active HoYoLAB account executes `/card` with non-zero games and omits `format` (or selects `img-dashboard`)
- **THEN** the system renders the Dashboard PNG image with card icons, overall win-rate donut, and ranked bar charts and attaches it in the Discord response

#### Scenario: Analytical Charts image output with snapshot series
- **WHEN** a user executes `/card` with `format: img-charts` and non-zero games
- **THEN** the system retrieves recorded snapshots for the account within the resolved `[start, end]` timeframe (appending the live data point when the end of the range is Present) and sends the rendered Charts PNG image containing the Meta Matrix scatter plot and trend chart

#### Scenario: Explicit embed fallback output
- **WHEN** a user executes `/card` with `format: embed` and non-zero games
- **THEN** the system responds with the three English Discord embeds containing application emojis, without generating or attaching an image

#### Scenario: Clamping out-of-range ranking count parameters for image rendering
- **WHEN** a user supplies `top_win_rate_count` or `top_use_count` below `1` or above the supported image rendering maximum
- **THEN** the system clamps the count to the supported range before rendering so image dimensions and remote icon fetches remain bounded
