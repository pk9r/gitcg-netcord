# Spec Delta

## MODIFIED Requirements

### Requirement: Query tracked match statistics and history
The system SHALL provide `/tcg-track stats` and `/tcg-track history` commands in English so users can inspect multi-embed win-rate summaries, form and streaks, canonicalized lineup performance, character performance, opponent matchups, and recent tracked matches computed strictly from matches with statistics inclusion enabled for their own linked HoYoLAB accounts.

#### Scenario: User views tracked match statistics
- **GIVEN** a user has tracked matches persisted for their active HoYoLAB account, including both included matches and skipped/non-whitelisted matches
- **WHEN** the user executes `/tcg-track stats` (optionally filtered by match type, recent days, character, or minimum games threshold)
- **THEN** the system SHALL aggregate only matches marked as included in statistics for that account, format win-rate percentages deterministically with `.` and no space before `%`, and reply in English with four embeds covering Overview & Form (overall W/L/win rate, current streak, best win streak, recent form over up to 10 matches, and per-mode breakdown when unfiltered by mode), Your Lineups (order-independent 3-character deck usage plus thresholded best and lowest win rates), Your Characters (most used plus thresholded best and lowest win rates), and Matchups & Opponents (most-faced and hardest opponent characters, most-faced opponent lineups, and frequent head-to-head opponents with at least 2 matches)

#### Scenario: User filters tracked match statistics by character
- **GIVEN** a user has tracked matches included in statistics using multiple lineups
- **WHEN** the user executes `/tcg-track stats` with a `character` filter
- **THEN** the system SHALL restrict all summary, form, lineup, character, and opponent matchup aggregations to included matches whose player lineup contains that character, and display the active character filter in the Overview scope

#### Scenario: User specifies minimum games threshold or invalid filter input
- **GIVEN** a user executes `/tcg-track stats` with a `minGames` threshold (integer or percentage, defaulting to `3`)
- **WHEN** the threshold is positive (or a valid non-negative percentage) and some characters or lineups have fewer matches than the threshold
- **THEN** the system SHALL exclude entries below the threshold from best and lowest win-rate rankings while still including them in usage counts, display a threshold notice when no entries qualify, and reject invalid non-positive `days` or malformed `minGames` inputs with an English error embed

#### Scenario: User uses autocomplete for match type or character filter
- **GIVEN** a user is typing the `matchType` or `character` option on `/tcg-track stats`
- **WHEN** Discord requests autocomplete choices
- **THEN** the system SHALL suggest matching mode names (from configured whitelisted modes and tracked match history for the user) or matching TCG character names (up to 25 choices)

#### Scenario: User queries stats for unlinked or another user's HoYoLAB account
- **GIVEN** a user has no active linked HoYoLAB account or specifies an `account` UID not belonging to their Discord user ID
- **WHEN** the user executes `/tcg-track stats`
- **THEN** the system SHALL reject the request with an English error message without exposing another user's tracked matches

#### Scenario: User has zero included tracked matches
- **GIVEN** a user has no tracked matches included in statistics for the selected filters (for example all matches were skipped, non-whitelisted, or did not use the filtered character)
- **WHEN** the user executes `/tcg-track stats`
- **THEN** the system SHALL respond with an English embed stating that no tracked matches are included in statistics for the selected scope

#### Scenario: User views tracked match history
- **GIVEN** a user has tracked matches persisted for their active HoYoLAB account
- **WHEN** the user executes `/tcg-track history`
- **THEN** the system SHALL display an English embed listing recent tracked matches with match type, opponent, lineup icons, outcome, server-adjusted timestamp, and whether each match is included or skipped
