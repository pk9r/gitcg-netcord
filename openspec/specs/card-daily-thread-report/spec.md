# card-daily-thread-report Specification

## Purpose

Enables Discord servers to configure approved report channels and allows thread owners to subscribe their Hoyolab accounts to automated daily Genius Invokation TCG statistics reports.

## Requirements

### Requirement: Register and unregister parent report channels
The system SHALL allow guild administrators with guild management permissions to register, unregister, and list parent channels approved for daily thread reporting via `/server report-channel` commands. All command descriptions, parameter descriptions, embed titles, fields, notices, and response messages SHALL be rendered completely in English.

#### Scenario: Register approved parent channel
- **WHEN** an authorized user executes `/server report-channel add` with a specified channel or the current channel in a guild
- **THEN** the system registers the channel as an approved daily report parent channel and replies with an English confirmation message

#### Scenario: Unregister parent channel
- **WHEN** an authorized user executes `/server report-channel remove` with a registered channel
- **THEN** the system removes the channel from the approved parent channels and replies with an English confirmation message

#### Scenario: List registered parent channels
- **WHEN** an authorized user executes `/server report-channel list` in a guild
- **THEN** the system displays an English embed listing all registered parent channels for the current guild

#### Scenario: Non-admin invocation restriction
- **WHEN** a user without `ManageGuild` or `Administrator` permissions attempts to execute `/server report-channel` commands
- **THEN** the system prevents invocation or replies with an English error message indicating server management permissions are required

### Requirement: Thread daily report subscription
The system SHALL allow the owner of a thread or an authorized subscriber to subscribe a Hoyolab account with daily snapshots enabled to daily statistics reports in that thread via `/card-snapshot report subscribe`, and SHALL permit an account to be subscribed to multiple destinations simultaneously. All command descriptions, parameter descriptions, notices, and response messages SHALL be rendered completely in English.

#### Scenario: Successful thread subscription with active account
- **GIVEN** a thread created under an approved parent channel
- **WHEN** the thread owner executes `/card-snapshot report subscribe` without specifying an account, and their active Hoyolab account has daily snapshots enabled
- **THEN** the system SHALL register the thread subscription for the active account and reply with an English confirmation message

#### Scenario: Successful thread subscription with specific account
- **GIVEN** a thread created under an approved parent channel
- **WHEN** the thread owner executes `/card-snapshot report subscribe` specifying an account UID they own with daily snapshots enabled
- **THEN** the system SHALL register the thread subscription for the specified account and reply with an English confirmation message

#### Scenario: Rejection when account has daily snapshots disabled
- **GIVEN** a user owns a Hoyolab account with daily snapshots disabled
- **WHEN** the user executes `/card-snapshot report subscribe` in a thread for that account
- **THEN** the system SHALL reject the subscription with an English error message instructing the user to enable daily snapshots first using `/card-snapshot daily enabled:True`

#### Scenario: Rejection when user is not thread owner
- **GIVEN** a user who is neither the thread owner nor the subscriber of an account in the thread
- **WHEN** the user attempts to execute `/card-snapshot report subscribe`
- **THEN** the system SHALL reject the request with an English error message stating only the thread owner or subscriber can manage subscriptions

#### Scenario: Rejection when thread is not in an approved parent channel
- **GIVEN** a thread whose parent channel is not registered as an approved report channel
- **WHEN** a thread owner executes `/card-snapshot report subscribe` inside that thread
- **THEN** the system SHALL reject the request with an English error message stating the thread does not belong to an approved report channel

#### Scenario: Rejection when executed outside a thread
- **GIVEN** a user executes `/card-snapshot report subscribe` in a regular server channel that is neither a thread nor a Direct Message channel
- **WHEN** the command is processed
- **THEN** the system SHALL reject the request with an English guidance message explaining that server subscriptions must be run inside a report thread, or in Direct Messages for private reports

#### Scenario: Multiple destination subscription allowed for same account
- **GIVEN** a Hoyolab account is already subscribed to reports in a Direct Message channel or another thread
- **WHEN** the user subscribes the account to a new approved thread
- **THEN** the system SHALL register the new subscription alongside existing subscriptions without overwriting previous destinations

### Requirement: Thread daily report unsubscription and listing
The system SHALL allow thread owners or account subscribers to unsubscribe accounts and list subscriptions via `/card-snapshot report` subcommands, including community server suggestions when listing in a thread. All command text, embed fields, and response messages SHALL be in English.

#### Scenario: Unsubscribe account from thread
- **GIVEN** a thread has an active account subscription
- **WHEN** the thread owner or the user who registered the subscription executes `/card-snapshot report unsubscribe` with that account
- **THEN** the system SHALL remove the subscription for that account and reply with an English confirmation message

#### Scenario: Rejection when user is neither thread owner nor subscriber
- **GIVEN** a user who is neither the thread owner nor the subscriber of an account in the thread
- **WHEN** the user attempts to execute `/card-snapshot report unsubscribe`
- **THEN** the system SHALL reject the request with an English error message stating that only the thread owner or subscriber can manage subscriptions

#### Scenario: List subscribed accounts in thread
- **GIVEN** a thread that has active subscriptions
- **WHEN** a user executes `/card-snapshot report list` inside that thread
- **THEN** the system SHALL display an English embed listing subscribed Hoyolab accounts with their UIDs and regions, append a section highlighting community servers configured for daily reports if available, and attach interactive Link Buttons for those community servers (up to 3)

#### Scenario: List when no accounts are subscribed
- **GIVEN** a thread with no active subscriptions
- **WHEN** a user executes `/card-snapshot report list` inside that thread
- **THEN** the system SHALL display an English embed stating that no accounts are currently subscribed in this thread, include a section with suggested report community servers if available, and attach interactive Link Buttons for those community servers

#### Scenario: List executed outside of a thread
- **GIVEN** a user executes `/card-snapshot report list` in a standard guild channel that is neither a thread nor a Direct Message channel
- **WHEN** the command is processed
- **THEN** the system SHALL return an informative English embed explaining that thread report listings are scoped to individual threads and personal listings are available in DMs, display available suggested community servers with report channels enabled, and attach interactive Link Buttons for those servers

#### Scenario: Filtering and eligibility for suggested report servers
- **GIVEN** candidate guilds configured in the database
- **WHEN** the system queries for report server suggestions
- **THEN** the system SHALL only include guilds that have both a non-empty public invite URL and at least one approved parent report channel, excluding the current guild if executed within a server

#### Scenario: Graceful behavior when no suggested servers exist
- **GIVEN** no registered guilds meet the criteria for public invites and approved report channels
- **WHEN** a user executes `/card-snapshot report list`
- **THEN** the system SHALL display the subscription status or thread guidance without rendering empty suggestion fields or empty button action rows

### Requirement: Automated daily thread report delivery
The system SHALL compute and post daily card statistics reports (including zero-match days) to active subscribed threads and Direct Message channels for every opted-in linked account (active or non-active) after its daily snapshot check, comparing against the game UID's prior system snapshot in English with culture-invariant percentages (`75.0%`).

#### Scenario: Daily report delivery for non-active opted-in account
- **GIVEN** a Discord user has switched their active HoYoLAB account to UID B, while UID A remains opted into daily snapshots with an active thread or DM subscription
- **WHEN** the daily snapshot check executes after UID A's server reset
- **THEN** the system SHALL deliver UID A's daily report embed to UID A's subscribed threads and DM channels even though UID A is not the user's active account

#### Scenario: Independent report delivery when multiple links share one game UID
- **GIVEN** Discord User A and Discord User B have both linked the same game UID with daily snapshots enabled and separate report destinations
- **WHEN** the daily snapshot check executes (either in the same batch or when User B's link runs after User A's link already persisted today's `daily-yyyyMMdd` snapshot)
- **THEN** the system SHALL reuse the shared snapshot for that game UID, update each link's checked date, and deliver the daily report to both User A's and User B's respective subscribed destinations

#### Scenario: Daily report comparison ignores user custom snapshots
- **GIVEN** a game UID has an earlier `Daily` or `GameVersion` snapshot and a more recent `UserCustom` snapshot created by a user
- **WHEN** the system computes the daily report delta for that game UID
- **THEN** the system SHALL select the most recent prior `Daily` or `GameVersion` snapshot for that game UID as the baseline and ignore `UserCustom` snapshots

#### Scenario: Daily report delivery when matches were played
- **GIVEN** an account has active thread or DM subscriptions and delta games played since the previous system snapshot is greater than zero
- **WHEN** the account's daily snapshot is captured
- **THEN** the system SHALL post an English embed to each subscribed thread and DM channel showing total games played, total wins, win rate, unified Characters Used section with role avatar icons, up to Top 10 most used action cards, and accurate game day period

#### Scenario: Daily report delivery to Direct Message channel
- **GIVEN** an account has an active Direct Message subscription
- **WHEN** the daily report delivery executes
- **THEN** the system SHALL send the report embed directly to the user's Discord DM channel

#### Scenario: Multi-day period representation when previous snapshots were missed
- **GIVEN** the span between the previous system snapshot and current snapshot encompasses more than one game day
- **WHEN** report delivery executes
- **THEN** the system SHALL format the Period field to display start date, end date, and total number of days (e.g., YYYY-MM-DD ~ YYYY-MM-DD (N days))

#### Scenario: Daily report delivery when zero matches were played
- **GIVEN** an account has active subscriptions, delta games played since the previous persisted system snapshot equals zero, and the span from the previous snapshot is one day or less (or no previous snapshot exists)
- **WHEN** daily report delivery executes
- **THEN** the system SHALL post an English embed to each subscribed destination informing that no matches were recorded for that server day (`"No matches were recorded for this server day."`), even when no new snapshot record was persisted for the current date

#### Scenario: Daily report delivery when zero matches were played across multiple consecutive days
- **GIVEN** an account has active subscriptions, no snapshot was persisted on prior idle days, and the span from the previous persisted system snapshot to the current server date is greater than one day with zero delta games played
- **WHEN** daily report delivery executes
- **THEN** the system SHALL post an English embed with the multi-day Period field (`YYYY-MM-DD ~ YYYY-MM-DD (N days)`) and a Notice stating `"No matches were recorded during this period."`

#### Scenario: Graceful handling of inaccessible or archived threads
- **GIVEN** a subscribed thread is deleted, archived, or inaccessible, or a user has blocked bot DMs (403 Forbidden)
- **WHEN** the system attempts to deliver a daily report
- **THEN** the system SHALL log the delivery failure, mark the subscription as disabled, and continue delivering reports to remaining destinations without crashing

#### Scenario: Culture-invariant win-rate percentage formatting across host locales
- **GIVEN** the application runs under a host culture where standard percent formatting inserts whitespace before `%` (such as Linux ICU defaults or `InvariantCulture`)
- **WHEN** the daily report embed formats overall win rate and per-character win rates
- **THEN** the system SHALL render percentages using `.` as the decimal separator and no space before `%` (for example, `75.0%`)

### Requirement: Automated Thread Creation and Subscription
The system SHALL automatically create a Discord thread within an approved parent channel and subscribe the user's Hoyolab account to daily reports when selected from the report destination picker. All thread names, initial messages, and notifications SHALL be rendered completely in English.

#### Scenario: Auto-create thread in approved channel
- **GIVEN** a user selects an approved parent channel in a guild to receive daily reports for a Hoyolab account
- **WHEN** the automated thread creation executes
- **THEN** the system SHALL create a public thread named `📊 TCG Daily - {Nickname} ({UID})`, post an initial welcome message mentioning the user, subscribe the account to the newly created thread, and return a link to the thread

#### Scenario: Reuse existing thread when account is already subscribed in guild
- **GIVEN** an account already has an active thread subscription in the target guild
- **WHEN** the user selects the guild for thread report setup
- **THEN** the system SHALL avoid creating a duplicate thread and return a message referencing the existing subscribed thread

#### Scenario: Rejection when target guild has no approved parent channels
- **GIVEN** a guild with no registered approved daily report channels
- **WHEN** automated thread creation is requested for that guild
- **THEN** the system SHALL reject the operation with an English message explaining that an administrator must first register an approved channel using `/server report-channel add`

### Requirement: Direct Message Report Subscription
The system SHALL allow users to subscribe their Hoyolab accounts to receive daily statistics reports directly in their Discord Direct Messages, unsubscribe accounts from DM reports, and inspect all personal report destinations via `/card-snapshot report` commands or interactive destination pickers without requiring server membership. All confirmation and notice messages SHALL be rendered completely in English.

#### Scenario: Successful DM report subscription
- **GIVEN** a user with daily snapshots enabled on a Hoyolab account
- **WHEN** the user selects the Direct Message destination option from an interactive prompt
- **THEN** the system SHALL open or retrieve the DM channel with the user, register the subscription with the DM channel ID, and reply with an English confirmation message

#### Scenario: Successful DM report subscription via slash command
- **GIVEN** a user executing commands inside their Discord Direct Message channel with the bot
- **WHEN** the user executes `/card-snapshot report subscribe` with an active or specified Hoyolab account that has daily snapshots enabled
- **THEN** the system SHALL register the DM subscription for that account and reply with an English confirmation message

#### Scenario: Rejection when daily snapshots are disabled for account
- **GIVEN** a user attempts to subscribe to DM reports for an account with daily snapshots disabled
- **WHEN** the DM subscription is requested via command or picker
- **THEN** the system SHALL reject the subscription with an English error message instructing the user to enable daily snapshots first

#### Scenario: Successful DM report unsubscription via slash command
- **GIVEN** a user with an active DM subscription for a Hoyolab account
- **WHEN** the user executes `/card-snapshot report unsubscribe` inside their Direct Message channel specifying that account
- **THEN** the system SHALL remove the DM subscription for that account and reply with an English confirmation message

#### Scenario: Unsubscribe non-subscribed account in DM
- **GIVEN** a user executing `/card-snapshot report unsubscribe` in DM for an account that is not subscribed to DM reports
- **WHEN** the command is processed
- **THEN** the system SHALL reply with an English message indicating that the account is not currently subscribed to daily reports in Direct Messages

#### Scenario: List personal report subscriptions in DM
- **GIVEN** a user executing `/card-snapshot report list` inside their Direct Message channel
- **WHEN** the user has active subscriptions in DMs or server threads
- **THEN** the system SHALL return an English embed listing all active report destinations associated with the user, categorized by Direct Messages and Server Threads with guild and channel references

#### Scenario: List personal report subscriptions in DM when none exist
- **GIVEN** a user executing `/card-snapshot report list` inside their Direct Message channel who has no active report subscriptions
- **WHEN** the command is processed
- **THEN** the system SHALL return an English embed stating that no active report destinations are configured, along with instructions on how to subscribe via `/card-snapshot report subscribe`

### Requirement: Manual HTTP trigger for daily snapshot and report delivery
The internal API service (`GitcgNetCord.InternalApi`) SHALL provide an HTTP endpoint on internal/unpublished networks to manually trigger capturing or updating today's daily snapshot and delivering daily reports for all opted-in linked accounts or a specified UID, regardless of whether those accounts are currently active, while `GitcgNetCord.MainApp` SHALL NOT expose this endpoint.

#### Scenario: Manual trigger for all active accounts with force update
- **WHEN** an authorized internal client sends a POST request to `/api/reports/daily/trigger` on `GitcgNetCord.InternalApi` without specifying a UID
- **THEN** the system processes all linked accounts with daily snapshots enabled (active and non-active), updates today's shared snapshot per game UID, delivers reports via Discord REST to each account's active subscribed destinations, and returns a JSON summary of the processed accounts

#### Scenario: Manual trigger for a specific Hoyolab account
- **WHEN** an internal client sends a POST request to `/api/reports/daily/trigger` on `GitcgNetCord.InternalApi` specifying a valid `uid` that is linked (including a non-active account)
- **THEN** the system processes the matching linked account(s) for that UID, updates today's shared snapshot, delivers reports via Discord REST to subscribed destinations for each matching account, and returns a JSON response indicating the results

#### Scenario: Manual trigger for non-existent or unmanaged UID
- **WHEN** an internal client sends a POST request to `/api/reports/daily/trigger` on `GitcgNetCord.InternalApi` with a `uid` that has no linked account with valid credentials
- **THEN** the system returns an error status indicating no matching account was found

### Requirement: Interactive local API documentation with Scalar
`GitcgNetCord.InternalApi` SHALL expose interactive OpenAPI documentation powered by Scalar at `/scalar/v1` in local `Development` mode (instead of `GitcgNetCord.MainApp`).

#### Scenario: Access Scalar API reference interface
- **WHEN** a user navigates to `/scalar/v1` on `GitcgNetCord.InternalApi` in a browser during local `Development` execution
- **THEN** the system serves the interactive Scalar API documentation interface listing available endpoints including `/api/reports/daily/trigger`
