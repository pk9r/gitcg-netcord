# Spec Delta

## MODIFIED Requirements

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
