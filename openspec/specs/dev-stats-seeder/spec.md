# dev-stats-seeder Specification

## Purpose

Provides an explicit, idempotent, non-production CLI data seeder (`MainApp --seed`) that populates sample HoYoLAB accounts, game versions, card snapshots, and tracked matches for immediate dashboard, chart, and worker verification.

## Requirements

### Requirement: Non-Production Guard and Explicit CLI Seeding Invocation
The `MainApp --seed` CLI mode SHALL only execute outside `Production` and SHALL exit cleanly without starting the Discord Gateway or Kestrel web server.

#### Scenario: Seeding blocked in Production environment
- **GIVEN** `MainApp` is invoked with `--seed` under `ASPNETCORE_ENVIRONMENT=Production`
- **WHEN** the startup entrypoint evaluates environment guards
- **THEN** the seeder MUST abort immediately with a non-zero exit code without modifying the database

#### Scenario: Seeding runs only when explicitly invoked
- **GIVEN** `MainApp` starts normally without `--seed`
- **WHEN** the host initializes services and database connections
- **THEN** `MainApp` SHALL NOT execute stats seeding automatically during normal application startup

### Requirement: Idempotent Sample Statistics and Account Seeding
Running `MainApp --seed` SHALL idempotently populate `DiscordUsers`, mock `HoyolabAccounts`, `ActiveHoyolabAccounts`, `GameVersions`, ~14 days of `CardSnapshots`, and ~30 `TrackedMatches`, resolving the target Discord user ID from `--discord-user-id` / `DevSeed:DiscordUserId`, Discord REST application owner (when `Discord:Token` is present), or a deterministic placeholder ID in offline `Development` mode.

#### Scenario: Repeated --seed runs do not duplicate records
- **GIVEN** `MainApp --seed` has already seeded a non-Production database
- **WHEN** `MainApp --seed` is executed a second time against the same database
- **THEN** existing seeded accounts, game versions, snapshots, and tracked matches SHALL be preserved or updated idempotently without duplicate rows or constraint errors

#### Scenario: Target Discord user ID resolution in offline Development mode
- **GIVEN** `ASPNETCORE_ENVIRONMENT=Development`, no `--discord-user-id` or `DevSeed:DiscordUserId` is supplied, and `Discord:Token` is absent
- **WHEN** `MainApp --seed` runs
- **THEN** the seeder SHALL fall back to a deterministic placeholder Discord user ID and populate all linked sample records without requiring Discord network access
