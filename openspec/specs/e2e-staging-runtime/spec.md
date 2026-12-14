# e2e-staging-runtime Specification

## Purpose

Provides an all-in-one Docker Compose runtime for Development E2E and Staging verification with isolated PostgreSQL and Redis services, EF Core bundle migration, OpenBao secret integration, external reverse-proxy network attachment (`proxy_net`), and clean Aspire AppHost defaults.

## Requirements

### Requirement: All-in-One E2E and Staging Container Stack
The repository SHALL provide a Docker Compose stack defining `postgres`, `redis`, `db-migrate`, optional `db-seed`, `main`, `match-tracker`, and `internal-api` services wired over an internal container network, while connecting only `main` to the shared external `proxy_net` network (`gitcg-main` alias) without publishing `main` or `internal-api` ports directly on the host.

#### Scenario: Staging startup executes migrations before application containers
- **GIVEN** the Compose stack starts with PostgreSQL, Redis, and Staging OpenBao configuration
- **WHEN** `db-migrate` runs prior to `main`, `match-tracker`, and `internal-api`
- **THEN** EF Core migrations SHALL be applied via the migration artifact before application containers start, and application startup SHALL never run `Database.Migrate()`

#### Scenario: Environment template separates Development and Staging settings
- **GIVEN** an operator or developer copies `.env.e2e.example` to an untracked `.env` file
- **WHEN** inspecting `.env.e2e.example`
- **THEN** it SHALL contain separated Development and Staging sections, default Staging to `HoyolabMock__Enabled=false` and `DEV_SEED_ENABLED=false`, and git SHALL ignore `.env*`

### Requirement: Staging OpenBao Secret Precedence Hygiene
When running the Compose stack in `Staging` with OpenBao configured at `OPENBAO_PATH=gitcg-netcord/staging`, Compose-supplied database and Redis connection strings SHALL remain effective unless explicitly overridden in OpenBao.

#### Scenario: Staging container stack connects to internal Postgres and Redis
- **GIVEN** `OPENBAO_MOUNT=secret` and `OPENBAO_PATH=gitcg-netcord/staging` contain `Discord:Token` without `ConnectionStrings:*`
- **WHEN** `main`, `match-tracker`, and `internal-api` start in `Staging`
- **THEN** all three services SHALL load Staging secrets from OpenBao while connecting to Compose `postgres` and `redis` using the Compose environment connection strings

### Requirement: Reverse Proxy Routing and Forwarded Headers Trust
`MainApp` SHALL trust forwarded `X-Forwarded-For` and `X-Forwarded-Proto` headers from the container proxy network (`proxy_net`), and `main` SHALL remain reachable over `proxy_net` (`gitcg-main:8080`) for the host-level HAProxy reverse proxy that blocks `/health`, `/alive`, and `/api/`.

#### Scenario: Host-level proxy blocks internal health and API routes
- **GIVEN** the host-level HAProxy fronts `gitcg-main:8080` over `proxy_net`
- **WHEN** a client requests `/health`, `/alive`, or `/api/` through the proxy
- **THEN** the proxy MUST reject the request with HTTP 403 while allowing `/auth/hoyolab`, `/`, and `/_blazor` WebSocket traffic to reach `main`

#### Scenario: MainApp accepts forwarded client IP and protocol from Docker proxy
- **GIVEN** `main` receives a request forwarded through a non-loopback Docker bridge proxy with `X-Forwarded-For` and `X-Forwarded-Proto: https`
- **WHEN** `MainApp` processes the request pipeline
- **THEN** `HttpContext.Request.Scheme` and `HttpContext.Connection.RemoteIpAddress` SHALL reflect the forwarded protocol and client IP

### Requirement: Clean Aspire AppHost Development Defaults
The committed Aspire `AppHost` development configuration SHALL NOT hardcode `UseRemotePostgres`, `UseRemoteRedis`, or machine-local database/Redis connection strings.

#### Scenario: AppHost starts without hardcoded remote backing overrides
- **GIVEN** a clean repository checkout without local user secrets overriding `AppBuilderOptions`
- **WHEN** `AppHost` loads `appsettings.Development.json`
- **THEN** `AppBuilderOptions:UseRemotePostgres` and `AppBuilderOptions:UseRemoteRedis` SHALL NOT be forced to `true` by committed JSON files
