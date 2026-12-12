# tcg-match-tracking Specification

## Purpose

Enables Discord users with linked HoYoLAB accounts to automatically track new Genshin Impact Genius Invokation TCG matches, receive real-time Discord match notifications, filter out non-competitive modes via a whitelist, exclude individual matches from statistics, and query tracked match history and win-rate summaries.

## Requirements

### Requirement: Enable and disable periodic TCG match tracking
The system SHALL allow users with a linked HoYoLAB account to enable or disable periodic TCG match tracking via `/tcg-track enable` and `/tcg-track disable` using English responses, seeding current recent matches silently as a baseline on activation.

#### Scenario: User enables match tracking with active account
- **GIVEN** a user has an active linked HoYoLAB account with match tracking disabled and two existing recent matches on HoYoLAB
- **WHEN** the user executes `/tcg-track enable`
- **THEN** the system SHALL enable match tracking for that account, record the current recent matches as an already-seen baseline without sending notifications or counting them into tracked statistics, ensure a DM notification destination is configured if no destination exists yet and DMs are reachable, and respond with an ephemeral confirmation embed in English

#### Scenario: User enables match tracking when DMs are disabled and no destination exists
- **GIVEN** a user has an active linked HoYoLAB account, no configured tracking destinations, and has Discord Direct Messages blocked
- **WHEN** the user executes `/tcg-track enable`
- **THEN** the system SHALL enable match tracking for the account and respond with an ephemeral English warning instructing the user to enable Direct Messages or subscribe to an approved server channel or thread via `/tcg-track subscribe`

#### Scenario: User disables match tracking
- **GIVEN** a user has match tracking enabled for their active HoYoLAB account
- **WHEN** the user executes `/tcg-track disable`
- **THEN** the system SHALL disable periodic match tracking for that account, preserve previously stored match records, and respond with an ephemeral English confirmation

#### Scenario: User invokes tracking toggle without linked account
- **GIVEN** a user has no active linked HoYoLAB account
- **WHEN** the user executes `/tcg-track enable` or `/tcg-track disable`
- **THEN** the system SHALL reject the request with an ephemeral English error directing the user to link an account via `/hoyolab list`

### Requirement: Manage match tracking notification destinations
The system SHALL allow users to subscribe, unsubscribe, and list match notification destinations in Direct Messages, approved server channels, or approved server threads via `/tcg-track subscribe`, `/tcg-track unsubscribe`, and `/tcg-track destinations` (with optional `channel` targeting) in English, enforcing approval rules and limiting thread management to the thread owner or an active subscriber in that thread.

#### Scenario: User subscribes in Direct Messages
- **GIVEN** a user executes `/tcg-track subscribe` inside a DM channel without specifying a `channel` parameter for their linked HoYoLAB account with tracking enabled
- **WHEN** the bot can resolve the user's DM channel
- **THEN** the system SHALL register the DM channel as an active match-tracking destination and reply with an ephemeral English confirmation

#### Scenario: User subscribes in an approved direct match-tracking channel
- **GIVEN** a guild text channel is registered as an approved direct match-tracking channel and a user has match tracking enabled on their linked HoYoLAB account
- **WHEN** the user executes `/tcg-track subscribe` inside that channel (or from another channel in the same guild with `channel` set to that approved channel)
- **THEN** the system SHALL register that guild channel as an active direct channel destination for the user's account and reply with an ephemeral English confirmation

#### Scenario: User unsubscribes their own account from a direct match-tracking channel
- **GIVEN** a user has an active match-tracking subscription for their HoYoLAB account in an approved direct server channel
- **WHEN** the user executes `/tcg-track unsubscribe` inside that channel (or from another channel in the same guild with `channel` set to that channel)
- **THEN** the system SHALL remove only that user's matching account subscription from that channel without affecting other users' subscriptions in the same channel and reply with an ephemeral English confirmation

#### Scenario: User specifies channel parameter in Direct Messages
- **GIVEN** a user executes `/tcg-track subscribe` or `/tcg-track unsubscribe` inside a Direct Message channel while specifying a `channel` argument
- **WHEN** the command is processed
- **THEN** the system SHALL reject the request with an ephemeral English error stating that specifying a target channel is only supported inside a server

#### Scenario: Thread owner subscribes in an approved report thread
- **GIVEN** a user is the owner of a Discord thread whose parent channel is registered as an approved report channel and has match tracking enabled on their linked account
- **WHEN** the user executes `/tcg-track subscribe` inside that thread (or with `channel` targeting that thread in the same guild)
- **THEN** the system SHALL register the thread as a match-tracking destination and reply with an ephemeral English confirmation

#### Scenario: Daily report subscriber subscribes in a bot-created daily report thread
- **GIVEN** a user is not the Discord `OwnerId` of a thread (for example, the thread was created by the bot for daily reports) whose parent channel is registered as an approved report channel, the user has an active daily-report subscription in that thread, and has match tracking enabled on their linked account
- **WHEN** the user executes `/tcg-track subscribe` inside that thread
- **THEN** the system SHALL register the thread as a match-tracking destination and reply with an ephemeral English confirmation

#### Scenario: Daily report subscriber unsubscribes in a bot-created daily report thread
- **GIVEN** a user is an active daily-report subscriber in a bot-created thread and has an active match-tracking subscription for their linked account in that thread
- **WHEN** the user executes `/tcg-track unsubscribe` inside that thread
- **THEN** the system SHALL remove the match-tracking subscription from that thread and reply with an ephemeral English confirmation

#### Scenario: Non-owner attempts to subscribe or unsubscribe in a thread
- **GIVEN** a user is neither the owner of the thread, nor an active match-tracking subscriber in that thread, nor an active daily-report subscriber in that thread
- **WHEN** the user executes `/tcg-track subscribe` or `/tcg-track unsubscribe` targeting the thread
- **THEN** the system SHALL deny the action with an ephemeral English permission error

#### Scenario: User with disabled daily report subscription and no match-tracking subscription attempts to subscribe in a bot-created thread
- **GIVEN** a user is not the Discord owner of a thread, has no active match-tracking subscription in that thread, and only has a disabled daily-report subscription (`IsEnabled = false`) in that thread
- **WHEN** the user executes `/tcg-track subscribe` or `/tcg-track unsubscribe` inside that thread
- **THEN** the system SHALL deny the action with an ephemeral English permission error

#### Scenario: User attempts to subscribe in an unapproved thread or non-thread guild channel
- **GIVEN** a user executes `/tcg-track subscribe` targeting a non-thread server channel not registered via `/server match-channel add`, or a thread whose parent channel is not approved
- **WHEN** the command is processed
- **THEN** the system SHALL reject the subscription with an ephemeral English message explaining that server match tracking requires an approved match-tracking channel, a thread under an approved report channel, or Direct Messages

#### Scenario: User lists active destinations
- **GIVEN** a user has match-tracking subscriptions in Direct Messages, approved direct server channels, and/or server threads
- **WHEN** the user executes `/tcg-track destinations`
- **THEN** the system SHALL display an ephemeral English embed categorizing active destinations by Direct Messages, Server Channels, and Server Threads with each subscribed account UID and destination reference

### Requirement: Manage approved direct match-tracking channels
The system SHALL allow guild administrators (`ManageGuild` or `Administrator` permissions) to register, unregister, and list text-capable server channels approved for direct TCG match-tracking subscriptions via `/server match-channel add`, `/server match-channel remove`, and `/server match-channel list` in English.

#### Scenario: Register approved direct match-tracking channel
- **GIVEN** a user with `ManageGuild` or `Administrator` permissions inside a Discord guild
- **WHEN** the user executes `/server match-channel add` specifying a text-capable guild channel (or omitting `channel` inside a valid guild text channel)
- **THEN** the system SHALL persist that channel as an approved direct match-tracking channel for the guild and reply with an ephemeral English confirmation message

#### Scenario: Reject non-text channel or thread during match-channel registration
- **GIVEN** an authorized guild administrator executes `/server match-channel add` inside a Discord thread or specifies a thread, forum, category, or voice channel
- **WHEN** the command is processed
- **THEN** the system SHALL reject the request with an ephemeral English error explaining that only standard guild text or announcement channels can be registered for direct match tracking

#### Scenario: Unregister match-tracking channel disables active subscriptions
- **GIVEN** a guild text channel is registered as an approved direct match-tracking channel and one or more users have active `MatchTrackingDestination` subscriptions targeting that channel
- **WHEN** an authorized administrator executes `/server match-channel remove` for that channel
- **THEN** the system SHALL remove the channel from the approved direct match-tracking channels list, disable (`IsEnabled = false`) all active match-tracking destinations pointing to that channel so deliveries stop immediately, and reply with an ephemeral English confirmation

#### Scenario: Unregister a channel that is not registered
- **GIVEN** an authorized administrator executes `/server match-channel remove` for a channel that is not registered as an approved direct match-tracking channel
- **WHEN** the command is processed
- **THEN** the system SHALL reply with an ephemeral English notice stating that the channel was not registered

#### Scenario: List approved direct match-tracking channels
- **GIVEN** a guild has zero or more approved direct match-tracking channels
- **WHEN** an authorized administrator executes `/server match-channel list`
- **THEN** the system SHALL display an ephemeral English embed listing the registered channels (or an English notice when none are configured)

#### Scenario: Non-admin or DM invocation of match-channel commands
- **GIVEN** a user without `ManageGuild` or `Administrator` permissions in a guild, or a user invoking the command in Direct Messages
- **WHEN** the user attempts to execute `/server match-channel add`, `remove`, or `list`
- **THEN** the system SHALL reject the invocation with an English error stating that guild context and server management permissions are required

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
