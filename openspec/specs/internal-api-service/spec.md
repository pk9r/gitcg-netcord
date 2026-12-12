# internal-api-service Specification

## Purpose

Hosts internal operational HTTP endpoints (`POST /api/reports/daily/trigger` and `Development`-only OpenAPI/Scalar documentation) in a standalone Gateway-free service isolated from `GitcgNetCord.MainApp` while sharing `GitcgNetCord.Core` persistence, caching, HoYoLAB, and Discord REST delivery services.

## Requirements

### Requirement: Standalone internal API host serves daily report trigger without Discord Gateway or background workers
The internal API service (`GitcgNetCord.InternalApi`) SHALL expose `POST /api/reports/daily/trigger` backed by shared `DailySnapshotProcessor` and deliver Discord reports directly via `NetCord.Rest.RestClient` (`AddDiscordRest`) without establishing a Discord Gateway connection, registering background snapshot/match-tracking workers, or registering Blazor Web UI routes.

#### Scenario: Internal API triggers snapshot processing and delivers reports via Discord REST
- **GIVEN** `GitcgNetCord.InternalApi` is configured with `Discord:Token` and database/cache access
- **WHEN** an internal client sends `POST /api/reports/daily/trigger`
- **THEN** the service processes due account snapshots, delivers daily reports directly via `RestClient` (falling back to placeholder icons if application emoji lookup fails), and returns a JSON `DailyReportTriggerResponse` summary without registering `GatewayClient` or `DailySnapshotWorker`

#### Scenario: Inaccessible destination disables subscription during internal API REST delivery
- **GIVEN** an account has an active thread or DM subscription that returns HTTP `403 Forbidden` or `404 NotFound`
- **WHEN** `DailyReportDeliveryService` sends the daily report via `RestClient`
- **THEN** the subscription SHALL be marked disabled in the shared database while delivery continues for remaining active destinations

### Requirement: Startup OpenBao and Discord token validation
The internal API service SHALL load optional OpenBao KV v2 configuration at startup and fail fast if OpenBao AppRole settings are incomplete or `Discord:Token` is missing or empty, without running EF Core runtime migrations.

#### Scenario: Internal API starts without Discord token
- **GIVEN** `Discord:Token` is missing or empty after configuration and OpenBao loading
- **WHEN** `InternalApiHost.Build` initializes the host
- **THEN** it MUST throw a startup validation error rather than starting without REST credentials

#### Scenario: Internal API starts with incomplete OpenBao AppRole credentials
- **GIVEN** `OPENBAO_ADDR` is configured without a complete `OPENBAO_ROLE_ID` and `OPENBAO_SECRET_ID` pair
- **WHEN** `InternalApiHost.Build` loads configuration
- **THEN** it MUST fail fast at startup

### Requirement: Readiness, liveness, and Development-only API documentation endpoints
The internal API service SHALL expose unredirected HTTP `/health` readiness and `/alive` liveness probes via `ServiceDefaults`, expose OpenAPI (`/openapi/v1.json`) and Scalar (`/scalar/v1`) exclusively in `Development`, and omit public Blazor Web UI endpoints (`/auth/hoyolab`).

#### Scenario: Readiness and liveness probes in Production without Development docs or Blazor routes
- **GIVEN** `GitcgNetCord.InternalApi` runs in `Production` with healthy dependencies
- **WHEN** requests are sent to `/health`, `/alive`, `/scalar/v1`, and `/auth/hoyolab`
- **THEN** `/health` and `/alive` SHALL return `200 OK`, `/health` SHALL return `503 Service Unavailable` when readiness checks fail, and `/scalar/v1` and `/auth/hoyolab` SHALL return `404 Not Found`

#### Scenario: Interactive Scalar documentation is available in Development
- **GIVEN** `GitcgNetCord.InternalApi` runs in `Development`
- **WHEN** a client requests `/openapi/v1.json` or `/scalar/v1`
- **THEN** the service SHALL serve the OpenAPI specification and Scalar UI listing `/api/reports/daily/trigger`

### Requirement: Independent container packaging and release cadence
The internal API service SHALL be packaged with its own `Dockerfile` (including an HTTP `/health` `HEALTHCHECK`) and released independently via `internal-api-v*` tags (`ghcr.io/<repo>-internal-api`), isolated from `release-v*` (`MainApp`) and `tracker-v*` (`MatchTracker`) releases, and deployed with host/public ports unpublished.

#### Scenario: MainApp excludes internal trigger and OpenAPI/Scalar routes after extraction
- **GIVEN** `GitcgNetCord.MainApp` runs in `Production` or `Development`
- **WHEN** `POST /api/reports/daily/trigger` is sent to `MainApp`
- **THEN** `MainApp` SHALL NOT expose `/api/reports/daily/trigger` (returning `404`/`405`) while still running `DailySnapshotWorker` and `VersionSnapshotWorker`
