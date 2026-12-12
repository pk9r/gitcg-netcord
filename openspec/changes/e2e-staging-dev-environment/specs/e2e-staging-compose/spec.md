# Spec Delta: E2E and Staging Docker Compose

## ADDED Requirements

### Requirement: One-Command Full-Stack Orchestration
The system SHALL provide a Docker Compose definition that starts PostgreSQL, Redis, one-shot schema migration, optional one-shot data seeding, `main`, `match-tracker`, `internal-api`, and `haproxy` with a single `docker compose up` invocation.

#### Scenario: Clean startup sequence with dependency ordering
- **GIVEN** valid environment settings in the compose environment file (either Staging with OpenBao or Dev without OpenBao)
- **WHEN** an operator executes `docker compose -f docker-compose.e2e.yml up`
- **THEN** PostgreSQL and Redis SHALL reach healthy states before the migration init job runs, the migration and seeding init jobs SHALL complete before `main`, `match-tracker`, and `internal-api` start, and `haproxy` SHALL wait for `main` health readiness

#### Scenario: Opt-in data seeding controlled by environment flag
- **GIVEN** the compose environment configures `DEV_SEED_ENABLED=false` (or omits it)
- **WHEN** the compose stack starts
- **THEN** the seeding init container SHALL exit cleanly with zero database modifications so clean staging deployments remain free of synthetic records

### Requirement: Non-Runtime Database Schema Migration in Compose
The compose stack SHALL apply EF Core migrations via an isolated init container executing EF Core CLI/bundle tooling before application services start, without introducing runtime `Database.Migrate()` or `EnsureCreated()` calls in application startup.

#### Scenario: Fresh database receives full schema before MainApp boots
- **GIVEN** an empty PostgreSQL volume in the compose stack
- **WHEN** the migration init job runs
- **THEN** all EF Core migrations SHALL be applied idempotently and recorded in `__EFMigrationsHistory` prior to starting `main`, `match-tracker`, and `internal-api`

### Requirement: Environment-Aware Secret Injection (Dev vs. Staging)
The compose stack SHALL support running `Development` without OpenBao configured and `Staging` with OpenBao configured via an untracked `.env` file, while committing only a secret-free `.env.e2e.example` template and excluding `.env*` and generated TLS keys from version control.

#### Scenario: Dev mode runs without OpenBao configured
- **GIVEN** `ASPNETCORE_ENVIRONMENT=Development` and `OPENBAO_ADDR` is omitted or empty in `.env`
- **WHEN** `main`, `match-tracker`, and `internal-api` start
- **THEN** OpenBao secret retrieval SHALL be skipped cleanly, and services SHALL run using direct `.env` values (e.g., `Discord__Token`) or headless `Development` mode when `Discord:AllowHeadlessInDevelopment=true`

#### Scenario: Staging mode resolves secrets from OpenBao without committed secrets
- **GIVEN** `ASPNETCORE_ENVIRONMENT=Staging` with OpenBao variables (`OPENBAO_ADDR`, `OPENBAO_MOUNT`, `OPENBAO_PATH`, `OPENBAO_NAMESPACE`, and AppRole or Token credentials) in untracked `.env`
- **WHEN** `main`, `match-tracker`, and `internal-api` start
- **THEN** all three .NET services SHALL resolve `Discord:Token` from OpenBao at startup, and git status MUST NOT track `.env` or generated local TLS certificates

### Requirement: HAProxy Reverse Proxy with Forwarded Headers and WebSockets
The compose stack SHALL include an HAProxy service listening on HTTP and HTTPS (using a local self-signed certificate when no external certificate is provided) that routes `/auth/hoyolab`, `/_blazor`, `/_framework/`, `/_content/`, `/js/`, stylesheets, and `/Error` to `main`, blocks `/health`, `/alive`, `/api/`, and internal endpoints from public ingress, and forwards `X-Forwarded-For`, `X-Forwarded-Proto`, and WebSocket `Upgrade` headers.

#### Scenario: Blazor Interactive Web Auth behind HAProxy
- **GIVEN** `haproxy` is running in front of `main` on the compose bridge network
- **WHEN** a browser accesses `https://localhost:<https-port>/auth/hoyolab?...`
- **THEN** HAProxy SHALL terminate TLS, forward `X-Forwarded-For` and `X-Forwarded-Proto: https`, proxy `/_blazor` WebSocket upgrades, and reject direct requests to `/health` or `/api/`
