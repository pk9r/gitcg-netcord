## MODIFIED Requirements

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

### Requirement: Manual HTTP trigger for daily snapshot and report delivery
The system SHALL provide an HTTP endpoint to manually trigger capturing or updating today's daily snapshot and delivering daily reports for all opted-in linked accounts or a specified UID, regardless of whether those accounts are currently active.

#### Scenario: Manual trigger for all active accounts with force update
- **WHEN** an authorized client sends a POST request to `/api/reports/daily/trigger` without specifying a UID
- **THEN** the system processes all linked accounts with daily snapshots enabled (active and non-active), updates today's shared snapshot per game UID, delivers reports to each account's active subscribed destinations, and returns a JSON summary of the processed accounts

#### Scenario: Manual trigger for a specific Hoyolab account
- **WHEN** a client sends a POST request to `/api/reports/daily/trigger` specifying a valid `uid` that is linked (including a non-active account)
- **THEN** the system processes the matching linked account(s) for that UID, updates today's shared snapshot, delivers reports to subscribed destinations for each matching account, and returns a JSON response indicating the results

#### Scenario: Manual trigger for non-existent or unmanaged UID
- **WHEN** a client sends a POST request to `/api/reports/daily/trigger` with a `uid` that has no linked account with valid credentials
- **THEN** the system returns an error status indicating no matching account was found
