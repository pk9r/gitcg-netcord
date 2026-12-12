# Spec Delta: Dev Stats Seeding

## ADDED Requirements

### Requirement: Explicit Non-Production Seeding Execution
The system SHALL expose an explicit CLI seeding mode (`--seed`) that runs standalone and exits without starting the Discord Gateway or web server, and MUST refuse execution when running in `Production`.

#### Scenario: Seeder refuses execution in Production
- **GIVEN** `ASPNETCORE_ENVIRONMENT=Production`
- **WHEN** the process is invoked with `--seed`
- **THEN** the seeder MUST abort with a non-zero exit code and perform zero database writes

#### Scenario: Normal application startup never runs seeding implicitly
- **GIVEN** `ASPNETCORE_ENVIRONMENT=Development` or `Staging` without `--seed`
- **WHEN** `MainApp` starts normally
- **THEN** no implicit database seeding SHALL occur during web host or Discord bot startup

### Requirement: Idempotent Multi-Feature Statistics Seed Dataset
When executed in a non-Production environment, the seeder SHALL idempotently populate deterministic baseline records covering linked HoYoLAB account state, game versions, multi-day card snapshots, and tracked matches so `/card`, `/card-snapshot`, `/tcg`, `/tcg-track stats`, `/tcg-track history`, `/dashboard`, and daily report comparisons all display non-empty results.

#### Scenario: Fresh database populated for all statistics features
- **GIVEN** a migrated empty PostgreSQL database in `Development` or `Staging`
- **WHEN** `--seed` completes
- **THEN** the database SHALL contain a `DiscordUser`, a mock `HoyolabAccount` (`IsDailySnapshotEnabled=true`, `IsMatchTrackingEnabled=true`), an `ActiveHoyolabAccount`, multiple `GameVersions`, at least 14 days of `CardSnapshots` spanning `Version`, `Daily`, and `UserCustom` types, and ~30 `TrackedMatches` spanning whitelisted match modes

#### Scenario: Re-running the seeder is idempotent
- **GIVEN** the database has already been seeded for the target Discord user
- **WHEN** `--seed` is executed a second time
- **THEN** it SHALL update or preserve existing deterministic seed records without creating duplicate `GameVersions`, `CardSnapshots`, `TrackedMatches`, or `HoyolabAccounts`

### Requirement: Target Discord User Resolution
The seeder SHALL bind seeded user, account, and snapshot records to the explicit `--discord-user-id` / `DevSeed:DiscordUserId` value when supplied, fall back to the bot application owner when `Discord:Token` is configured, or use a deterministic placeholder ID when running offline in `Development`.

#### Scenario: Explicit Discord User ID supplied
- **GIVEN** `--discord-user-id 123456789012345678` (or `DevSeed:DiscordUserId`) is provided
- **WHEN** `--seed` executes
- **THEN** the seeded account and snapshots SHALL be bound to Discord user `123456789012345678` without requiring OpenBao or Discord API calls

#### Scenario: Automatic fallback to Discord application owner
- **GIVEN** no explicit Discord user ID is supplied and a valid `Discord:Token` is configured (directly or via OpenBao)
- **WHEN** `--seed` executes
- **THEN** the seeder SHALL query the current Discord application metadata to resolve the owner's Discord user ID (or team owner ID when team-owned) and bind the seeded records to that user

#### Scenario: Offline fallback in Development without Discord token
- **GIVEN** `ASPNETCORE_ENVIRONMENT=Development`, no explicit Discord user ID is supplied, and `Discord:Token` is absent
- **WHEN** `--seed` executes
- **THEN** the seeder SHALL bind the seeded records to a deterministic placeholder Discord user ID and log a notice so DB seeding still succeeds offline
