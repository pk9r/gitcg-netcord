# Spec Delta

## MODIFIED Requirements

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
