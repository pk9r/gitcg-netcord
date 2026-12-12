## MODIFIED Requirements

### Requirement: Match type whitelist filtering and notification behavior
The system SHALL evaluate each newly detected match against a configurable `MatchType` whitelist (`Matching Mode`, `Arena of Champions`, `Teammate Invitation` by default) and deliver an English Discord notification with a rendered match-card image (falling back to a structured text embed when rendering fails) plus Current Streak and Today's W-L context computed at the 04:00 AM server reset boundary.

#### Scenario: Whitelisted match detected
- **GIVEN** a tracking-enabled account completes a new match with `match_type` equal to `"Matching Mode"`, `"Arena of Champions"`, or `"Teammate Invitation"` and match-card image rendering succeeds
- **WHEN** the match is processed
- **THEN** the system SHALL persist the match record with statistics inclusion enabled, render an English match-card PNG showing outcome, match type, player names, and character portraits with names for both lineups, attach it with a compact embed showing Current Streak and Today's W-L (using the 04:00 AM server reset boundary across included matches for that `GameUid`), statistics status, and timestamp/UID footer, and send it to all active tracking destinations

#### Scenario: Whitelisted match detected when image rendering fails
- **GIVEN** a tracking-enabled account completes a new whitelisted match and match-card image rendering fails or is unavailable
- **WHEN** the match notification is built
- **THEN** the system SHALL fall back to a structured English text embed containing player lineups, outcome, Current Streak, Today's W-L, statistics status, and timestamp/UID footer without dropping the notification

#### Scenario: Non-whitelisted match detected
- **GIVEN** a tracking-enabled account completes a new match with `match_type` equal to `"Duel"`, `"Heated Battle Mode"`, or an unrecognized mode outside the whitelist
- **WHEN** the match is processed
- **THEN** the system SHALL send an English match notification clearly labeled as excluded from statistics (with match-card image or text fallback and overall tracked Current Streak / Today's W-L context), advance the seen-match window so the match is not re-notified, and SHALL NOT count the match in tracked statistics

### Requirement: Interactive per-match statistics exclusion and restoration
The system SHALL attach an interactive toggle button to Discord notifications only for configurable toggleable match types (`Teammate Invitation` by default), keeping random matchmaking modes permanently included in statistics, and allow any Discord user with an active linked HoYoLAB account for that match's `GameUid` to exclude or restore toggleable matches with in-place context updates.

#### Scenario: Toggleable teammate match notification renders Exclude button
- **GIVEN** a newly detected match has `match_type` in the configured toggleable modes (`"Teammate Invitation"` by default)
- **WHEN** the notification message is built
- **THEN** the system SHALL attach an `[Exclude from Stats]` button beneath the notification

#### Scenario: Random matchmaking mode notification omits Exclude button
- **GIVEN** a newly detected match has `match_type` equal to `"Matching Mode"` or `"Arena of Champions"` (whitelisted but not toggleable)
- **WHEN** the notification message is built
- **THEN** the system SHALL include the match in statistics and SHALL NOT attach an `[Exclude from Stats]` or `[Restore to Stats]` button

#### Scenario: Owner excludes a whitelisted match from statistics
- **GIVEN** a notification was posted for a toggleable whitelisted match (for example `"Teammate Invitation"`) with an `[Exclude from Stats]` button
- **WHEN** a Discord user with an active (non-deleted) linked account for the match's `GameUid` clicks `[Exclude from Stats]`
- **THEN** the system SHALL mark the stored match record as excluded from statistics, update the notification embed in place using the match's stored `GameUid` and `Region` to indicate exclusion and refresh Current Streak and Today's W-L, and replace the button label with `[Restore to Stats]`

#### Scenario: Owner restores an excluded whitelisted match
- **GIVEN** a toggleable whitelisted match notification currently shows an excluded notice and a `[Restore to Stats]` button
- **WHEN** a Discord user with an active (non-deleted) linked account for the match's `GameUid` clicks `[Restore to Stats]`
- **THEN** the system SHALL mark the stored match record as included in statistics, update the notification embed in place with refreshed Current Streak and Today's W-L, and switch the button back to `[Exclude from Stats]`

#### Scenario: Toggle invoked on a non-toggleable match
- **GIVEN** a button interaction targets a stored match whose `match_type` is not in the configured toggleable modes (for example an older `"Matching Mode"` or `"Arena of Champions"` notification) or is non-whitelisted
- **WHEN** the interaction is processed
- **THEN** the system SHALL reject the modification with an ephemeral English notice without changing `IsStatsIncluded`

#### Scenario: Another Discord user clicks the toggle button in a shared thread
- **GIVEN** a toggleable match notification was posted in a shared server channel or thread for `GameUid` `800123456`
- **WHEN** User B without an active (non-deleted) linked HoYoLAB account for `800123456` clicks `[Exclude from Stats]` or `[Restore to Stats]` on that notification
- **THEN** the system SHALL reject the interaction with an ephemeral English permission error without modifying the match record

#### Scenario: User who unlinked the account clicks the toggle button
- **GIVEN** a user previously linked `GameUid` `800123456` and received a toggleable match notification, then removed that HoYoLAB account from their Discord profile
- **WHEN** that user clicks `[Exclude from Stats]` or `[Restore to Stats]` on the notification
- **THEN** the system SHALL reject the interaction with an ephemeral English permission error without modifying the match record

#### Scenario: Non-whitelisted match has no inclusion toggle
- **GIVEN** a notification was sent for a non-whitelisted match such as `"Duel"` or `"Heated Battle Mode"`
- **WHEN** the notification message is rendered
- **THEN** the system SHALL NOT provide an active button to include that match in statistics

### Requirement: Query tracked match statistics and history
The system SHALL provide `/tcg-track stats` as a single public interactive message with `Overview`, `Lineups`, `Characters`, and `Matchups` tabs plus quick timeframe buttons (`7d`, `30d`, `All`) restricted to the command invoker, rendering a Skia visual overview on the `Overview` tab (with text fallback), alongside `/tcg-track history` in English.

#### Scenario: User views tracked match statistics
- **GIVEN** a user has tracked matches persisted for the `GameUid` of their active HoYoLAB account, including both included matches and skipped/non-whitelisted matches
- **WHEN** the user executes `/tcg-track stats` (optionally filtered by match type, recent days, character, or minimum games threshold)
- **THEN** the system SHALL aggregate only matches marked as included in statistics for that `GameUid`, format win-rate percentages deterministically with `.` and no space before `%`, render a Skia overview PNG on the `Overview` tab (KPIs, streak, recent form timeline, mode breakdown, top lineups) with graceful text-embed fallback if rendering fails, and reply in English with a single interactive message containing tab (`Overview`, `Lineups`, `Characters`, `Matchups`) and timeframe (`7d`, `30d`, `All`) buttons

#### Scenario: Command invoker switches tabs or timeframe on stats message
- **GIVEN** a user ran `/tcg-track stats` and received the interactive stats message
- **WHEN** the same user clicks `Lineups`, `Characters`, `Matchups`, `Overview`, or a timeframe button (`7d`, `30d`, `All`)
- **THEN** the system SHALL update the message in place to display the selected section (with character names shown alongside emojis in lineup rankings) or recomputed timeframe without requiring the slash command to be re-run

#### Scenario: Another user clicks interactive stats buttons
- **GIVEN** User A ran `/tcg-track stats` in a public guild channel
- **WHEN** User B clicks any tab or timeframe button on User A's stats message
- **THEN** the system SHALL keep User A's message unchanged and respond to User B with an ephemeral English notice instructing them to run `/tcg-track stats` themselves

#### Scenario: User views tracked match statistics across re-linked or transferred Discord accounts
- **GIVEN** tracked matches were previously stored for `GameUid` `800123456` and the user links `800123456` on a new or re-added HoYoLAB link
- **WHEN** the user executes `/tcg-track stats`
- **THEN** the system SHALL include all historical included matches stored for `GameUid` `800123456` regardless of which Discord user originally recorded them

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
- **THEN** the system SHALL suggest matching mode names (from configured whitelisted modes and tracked match history matching any `GameUid` currently linked to the user's Discord ID) or matching TCG character names (up to 25 choices)

#### Scenario: User queries stats for unlinked or another user's HoYoLAB account
- **GIVEN** a user has no active linked HoYoLAB account or specifies an `account` UID not belonging to their Discord user ID
- **WHEN** the user executes `/tcg-track stats`
- **THEN** the system SHALL reject the request with an English error message without exposing another user's tracked matches

#### Scenario: User has zero included tracked matches
- **GIVEN** a user has no tracked matches included in statistics for the selected filters (for example all matches were skipped, non-whitelisted, or did not use the filtered character)
- **WHEN** the user executes `/tcg-track stats`
- **THEN** the system SHALL respond with an English embed stating that no tracked matches are included in statistics for the selected scope

#### Scenario: User views tracked match history
- **GIVEN** a user has tracked matches persisted for the `GameUid` of their active HoYoLAB account
- **WHEN** the user executes `/tcg-track history`
- **THEN** the system SHALL display an English embed listing recent tracked matches with match type, opponent, lineup icons, outcome, server-adjusted timestamp, and whether each match is included or skipped
