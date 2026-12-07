# Spec Delta

## MODIFIED Requirements

### Requirement: Time-range statistics display in card command
The system SHALL calculate and display delta card statistics between two points in time when `version`, `from`, or `to` parameters are specified in the `/card` command, rendering results in the selected `format` (`img-dashboard` by default, `img-charts`, or `embed`). All rendered images, embeds, field headers, notices, and messages SHALL be presented completely in English, and win-rate percentages SHALL format deterministically without locale-dependent whitespace between the numeric percentage and `%` (for example, `75.00%`) regardless of host OS culture.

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

## ADDED Requirements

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
