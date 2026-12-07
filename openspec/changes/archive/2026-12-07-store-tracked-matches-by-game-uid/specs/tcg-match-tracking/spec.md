# Spec Delta

## MODIFIED Requirements

### Requirement: Periodic match polling and sliding-window detection
The system SHALL periodically poll recent matches for tracking-enabled HoYoLAB accounts, detect newly completed matches by comparing ordered match windows and composite match signatures without relying on `game_id` uniqueness, and persist tracked matches keyed by in-game `GameUid` and `Region` independently of Discord users while deduplicating shared-UID matches across concurrent trackers.

#### Scenario: New matches detected across overlapping window
- **GIVEN** the previous poll recorded recent matches `[M1, M2, M3]` (oldest to newest) and the current poll returns `[M2, M3, M4]` where `M4` shares the same `game_id` as `M3`
- **WHEN** the periodic polling cycle runs for that account
- **THEN** the system SHALL detect only `M4` as a new match, persist it under the account's `GameUid` and `Region`, preserve chronological delivery order, and update the stored window to `[M2, M3, M4]`

#### Scenario: Consecutive identical matches within the same minute
- **GIVEN** a player plays two consecutive matches in the same minute against the same opponent with identical lineups, match type, and result, shifting the window from `[M1, M2, M3]` to `[M2, M3, M3']`
- **WHEN** the periodic polling cycle runs
- **THEN** the system SHALL detect `M3'` as one new match via tail-to-prefix window alignment and persist a distinct `TrackedMatch` record rather than discarding it as a duplicate

#### Scenario: Multiple Discord users track the same game UID
- **GIVEN** Discord User A and Discord User B both have active HoYoLAB links for the same `GameUid` with match tracking enabled and separate notification destinations
- **WHEN** a polling cycle detects the same newly completed match for both accounts
- **THEN** the system SHALL persist only one `TrackedMatch` record for that match under `GameUid` (reusing the existing record for subsequent trackers) and deliver notifications referencing that match to both User A's and User B's active destinations

#### Scenario: Replays hidden or HoYoLAB authentication failure
- **GIVEN** a tracking-enabled account returns hidden replays, an authentication error, or a transient HTTP error during polling
- **WHEN** the polling cycle processes that account
- **THEN** the system SHALL log the failure, skip updating the baseline window for that account without fabricating matches, and continue polling remaining tracking-enabled accounts

### Requirement: Interactive per-match statistics exclusion and restoration
The system SHALL attach an interactive toggle button to Discord notifications for whitelisted matches allowing any Discord user with an active linked HoYoLAB account for that match's `GameUid` to exclude an unsuitable match (such as an unwanted `Teammate Invitation` game) from statistics or restore it later.

#### Scenario: Owner excludes a whitelisted match from statistics
- **GIVEN** a notification was posted for a whitelisted match (for example `"Teammate Invitation"`) with an `[Exclude from Stats]` button
- **WHEN** a Discord user with an active (non-deleted) linked account for the match's `GameUid` clicks `[Exclude from Stats]`
- **THEN** the system SHALL mark the stored match record as excluded from statistics, update the notification embed in place using the match's stored `GameUid` and `Region` to indicate it is excluded from statistics, and replace the button label with `[Restore to Stats]`

#### Scenario: Owner restores an excluded whitelisted match
- **GIVEN** a whitelisted match notification currently shows an excluded notice and a `[Restore to Stats]` button
- **WHEN** a Discord user with an active (non-deleted) linked account for the match's `GameUid` clicks `[Restore to Stats]`
- **THEN** the system SHALL mark the stored match record as included in statistics, update the notification embed to reflect active inclusion, and switch the button back to `[Exclude from Stats]`

#### Scenario: Another Discord user clicks the toggle button in a shared thread
- **GIVEN** a whitelisted match notification was posted in a shared server channel or thread for `GameUid` `800123456`
- **WHEN** User B without an active (non-deleted) linked HoYoLAB account for `800123456` clicks `[Exclude from Stats]` or `[Restore to Stats]` on that notification
- **THEN** the system SHALL reject the interaction with an ephemeral English permission error without modifying the match record

#### Scenario: User who unlinked the account clicks the toggle button
- **GIVEN** a user previously linked `GameUid` `800123456` and received a whitelisted match notification, then removed that HoYoLAB account from their Discord profile
- **WHEN** that user clicks `[Exclude from Stats]` or `[Restore to Stats]` on the notification
- **THEN** the system SHALL reject the interaction with an ephemeral English permission error without modifying the match record

#### Scenario: Non-whitelisted match has no inclusion toggle
- **GIVEN** a notification was sent for a non-whitelisted match such as `"Duel"` or `"Heated Battle Mode"`
- **WHEN** the notification message is rendered
- **THEN** the system SHALL NOT provide an active button to include that match in statistics

### Requirement: Query tracked match statistics and history
The system SHALL provide `/tcg-track stats` and `/tcg-track history` commands in English so users can inspect multi-embed win-rate summaries, form and streaks, canonicalized lineup performance, character performance, opponent matchups, and recent tracked matches computed strictly from matches with statistics inclusion enabled for the `GameUid` of their own linked HoYoLAB accounts.

#### Scenario: User views tracked match statistics
- **GIVEN** a user has tracked matches persisted for the `GameUid` of their active HoYoLAB account, including both included matches and skipped/non-whitelisted matches
- **WHEN** the user executes `/tcg-track stats` (optionally filtered by match type, recent days, character, or minimum games threshold)
- **THEN** the system SHALL aggregate only matches marked as included in statistics for that `GameUid`, format win-rate percentages deterministically with `.` and no space before `%`, and reply in English with four embeds covering Overview & Form (overall W/L/win rate, current streak, best win streak, recent form over up to 10 matches, and per-mode breakdown when unfiltered by mode), Your Lineups (order-independent 3-character deck usage plus thresholded best and lowest win rates), Your Characters (most used plus thresholded best and lowest win rates), and Matchups & Opponents (most-faced and hardest opponent characters, most-faced opponent lineups, and frequent head-to-head opponents with at least 2 matches)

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

### Requirement: Cleanup on account removal and inaccessible destinations
The system SHALL stop periodic match tracking and disable active tracking destinations when a linked HoYoLAB account is removed or when a Discord destination becomes inaccessible, while preserving historical tracked match records under `GameUid`.

#### Scenario: Linked HoYoLAB account is removed
- **GIVEN** a user has match tracking enabled and active notification destinations for a linked HoYoLAB account
- **WHEN** the user removes that HoYoLAB account
- **THEN** the system SHALL disable match tracking and active tracking destinations for that account while retaining all existing `TrackedMatch` records under `GameUid`

#### Scenario: Discord destination returns Forbidden or NotFound during delivery
- **GIVEN** a tracking notification delivery attempt to a DM channel or server thread fails with HTTP 403 Forbidden or HTTP 404 NotFound
- **WHEN** the delivery service handles the failure
- **THEN** the system SHALL disable that tracking destination so subsequent matches do not repeatedly fail delivery to it
