# card-periodic-stats Specification

## Purpose

Enables tracking and displaying Genius Invokation TCG card statistics over specific time intervals, including game versions and user-created snapshot milestones.

## Requirements

### Requirement: Periodic snapshot capture for game versions
The system SHALL maintain a catalog of game versions and automatically capture a card statistics snapshot for all active Hoyolab accounts upon the release of each new version.

#### Scenario: Scheduled version release snapshot
- **WHEN** the current time reaches or exceeds a game version's release date and that version has not been snapshotted
- **THEN** the system fetches card statistics for all active accounts with rate limiting and saves each account's snapshot tagged with the version number

#### Scenario: Account failure resilience during batch capture
- **WHEN** fetching stats for an individual account fails due to expired tokens, network errors, or API rate limits
- **THEN** the system logs the failure, marks the account error, and continues processing remaining accounts without aborting the batch

### Requirement: Periodic daily snapshot capture for opt-in accounts
The system SHALL periodically check and capture daily card statistics snapshots for active Hoyolab accounts that have opted into daily snapshots, timed according to each account's game server daily reset, and SHALL avoid persisting duplicate daily snapshots when total games have not changed since the account's latest recorded snapshot.

#### Scenario: Scheduled daily snapshot capture after server reset
- **WHEN** the current time passes the game server reset time (04:00 AM server time) for an active account with daily snapshots enabled, the server date has not yet been checked, and either the account has no prior snapshot or fetched total games differ from the latest prior snapshot
- **THEN** the system fetches the account's card statistics, persists a snapshot tagged as Daily named `daily-yyyyMMdd`, and records the current server date as checked

#### Scenario: Skip persisting unchanged daily snapshot
- **WHEN** the current time passes the game server reset time (04:00 AM server time) for an active account with daily snapshots enabled, the server date has not yet been checked, and the account already has a prior snapshot whose total games equal the fetched total games
- **THEN** the system skips creating a new `daily-yyyyMMdd` snapshot record while still recording the current server date as checked

#### Scenario: Skip duplicate daily capture
- **WHEN** an account has already been checked for the current server date or already has a snapshot recorded with the name `daily-yyyyMMdd` for the current server date
- **THEN** the system skips capturing for that date

### Requirement: User daily snapshot configuration
The system SHALL allow users to enable or disable automatic daily snapshot capture for their currently active Hoyolab account.

#### Scenario: User enables daily snapshots
- **WHEN** a user executes `/card-snapshot daily enabled:True` with an active Hoyolab account
- **THEN** the system enables daily snapshot capture for that account and confirms with a success message

#### Scenario: User disables daily snapshots
- **WHEN** a user executes `/card-snapshot daily enabled:False` with an active Hoyolab account
- **THEN** the system disables daily snapshot capture for that account and confirms with a success message

### Requirement: User custom card snapshots
The system SHALL allow users to manually capture, list, and delete custom named snapshots of their current card statistics.

#### Scenario: User creates custom snapshot
- **WHEN** a user executes `/card-snapshot save` with a custom name
- **THEN** the system retrieves the user's current Hoyolab card stats and persists a new snapshot tagged with the provided name

#### Scenario: User lists snapshots
- **WHEN** a user executes `/card-snapshot list`
- **THEN** the system displays available version and custom snapshots for their active account with creation dates and displays the count of daily snapshots in the footer

#### Scenario: User deletes custom snapshot
- **WHEN** a user executes `/card-snapshot delete` with a valid custom snapshot name
- **THEN** the system removes the snapshot from the database and confirms deletion

#### Scenario: User attempts to delete non-custom snapshot
- **WHEN** a user executes `/card-snapshot delete` with a daily or game version snapshot name
- **THEN** the system rejects the deletion with an error message stating that only custom snapshots can be deleted

### Requirement: Time-range statistics display in card command
The system SHALL calculate and display delta card statistics for `version`, `from`, or `to` ranges in `/card`, rendering results in the selected `format` (`img-dashboard` default, `img-charts`, or `embed`). All rendered text SHALL be in English, with win-rate percentages formatted deterministically without whitespace before `%` (e.g., `75.00%`) regardless of host culture.

#### Scenario: View statistics for a single game version
- **WHEN** a user runs `/card` with `version: "4.7"` and omits `format`
- **THEN** the system retrieves the snapshot at version 4.7 as start and version 4.8 as end, computes the difference in use counts and wins, and sends the Dashboard PNG image attachment in English

#### Scenario: View statistics from a snapshot to current time
- **WHEN** a user runs `/card` with `from: "5.6"` and no `to` parameter
- **THEN** the system uses the version 5.6 snapshot as start and live Hoyolab data as end, computing delta statistics to the present and rendering the statistics output in English using the selected format

#### Scenario: No matches played in selected period
- **WHEN** a user requests a period during which no matches were played (delta games equals zero)
- **THEN** the system displays an English embed informing the user that no matches were recorded in that timeframe ("No matches were recorded during this period.") regardless of the selected `format`

#### Scenario: Missing start snapshot for account
- **WHEN** a user requests a period for which their account has no recorded start snapshot
- **THEN** the system responds with an English error embed indicating no snapshot exists ("Data Not Found") and suggests the earliest available snapshot

#### Scenario: Culture-invariant win-rate percentage formatting in periodic statistics embeds
- **GIVEN** the application runs under a host culture where standard percent formatting inserts whitespace before `%`
- **WHEN** the `/card` command formats overall win rate and character best/lowest win rates for either image or embed output
- **THEN** the system SHALL render percentages with two decimal places, `.` as the decimal separator, and no space before `%` (for example, `75.00%`)

### Requirement: Snapshot autocomplete support
The system SHALL provide autocomplete suggestions for version and snapshot parameters in the `/card` command using English labels.

#### Scenario: Autocomplete suggestions for range parameters
- **WHEN** a user focuses or types into the `from`, `to`, or `version` parameters in `/card`
- **THEN** the system returns matching game versions (labeled `Version <X.Y>`), user custom snapshot names, and the "Present (Live)" option where applicable

#### Scenario: Smart filter for daily snapshots in autocomplete
- **WHEN** a user types a query matching "daily" or date patterns into `from` or `to` parameters
- **THEN** the system includes matching daily snapshots in autocomplete suggestions, but excludes them when the input is empty or does not match daily patterns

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
