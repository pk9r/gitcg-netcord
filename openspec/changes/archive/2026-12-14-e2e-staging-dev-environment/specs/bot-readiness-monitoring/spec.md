# Spec Delta

## MODIFIED Requirements

### Requirement: Fail-Fast Startup Validation on Missing Bot Credentials
The application SHALL validate that required bot credentials (specifically the Discord bot token `Discord:Token`) are provided during bootstrapping. If the token is null, empty, or whitespace, the host startup MUST fail immediately by throwing an explicit exception to prevent running in a broken state, unless running in `Development` (`IsDevelopment()`) with `Discord:AllowHeadlessInDevelopment` explicitly set to `true`.

#### Scenario: Missing or empty Discord token on startup
- **GIVEN** the application configuration lacks a valid `Discord:Token` value and `Discord:AllowHeadlessInDevelopment` is not enabled in `Development`
- **WHEN** the application starts up
- **THEN** the application MUST abort immediately with an `InvalidOperationException` and the process exits with a non-zero exit code

#### Scenario: Valid Discord token provided on startup
- **GIVEN** the application configuration contains a valid `Discord:Token` value
- **WHEN** the application starts up
- **THEN** the application SHALL proceed with host construction and start background hosted services normally

#### Scenario: Explicit headless opt-in allowed only in Development
- **GIVEN** the application runs in `Development` (`IsDevelopment()`) without `Discord:Token` and `Discord:AllowHeadlessInDevelopment` is `true`
- **WHEN** the application starts up
- **THEN** `MainApp` SHALL skip Discord Gateway startup and serve web, database, and API endpoints normally

#### Scenario: Headless opt-in rejected in Staging and Production
- **GIVEN** the application runs in `Staging` or `Production` without `Discord:Token` and `Discord:AllowHeadlessInDevelopment` is `true`
- **WHEN** the application starts up
- **THEN** the application MUST still abort immediately with an `InvalidOperationException`

### Requirement: Readiness and Liveness Health Check Probes
The system SHALL expose uncached HTTP `/health` (readiness) and `/alive` (liveness) endpoints across all hosting environments with a 5-second timeout. The `/health` endpoint MUST reflect dependent service availability and real-time bot readiness (returning 503 when unready and 200 when ready, or 200 when headless `Development` mode is active).

#### Scenario: Readiness probe while bot is connecting
- **GIVEN** the application is running in any environment (`Development`, `Staging`, or `Production`) without headless `Development` mode active and the Discord bot is not yet ready
- **WHEN** an HTTP GET request is received at `/health`
- **THEN** the endpoint MUST return HTTP status 503 (Service Unavailable) with an `Unhealthy` payload describing that the Discord bot is connecting

#### Scenario: Readiness probe after bot is ready
- **GIVEN** the bot is connected and ready on Discord Gateway in any environment (`Development` or `Production`)
- **WHEN** an HTTP GET request is received at `/health`
- **THEN** the endpoint MUST return HTTP status 200 (OK) with a `Healthy` payload containing the bot username and latency

#### Scenario: Readiness probe in explicit headless Development mode
- **GIVEN** `MainApp` is running in `Development` with `Discord:AllowHeadlessInDevelopment=true`, no `Discord:Token`, and healthy database and cache dependencies
- **WHEN** an HTTP GET request is received at `/health`
- **THEN** the endpoint SHALL return HTTP status 200 (OK) without blocking on Discord Gateway connectivity

#### Scenario: Liveness probe during process lifetime
- **GIVEN** the web host process is active and responsive in any environment (`Development` or `Production`)
- **WHEN** an HTTP GET request is received at `/alive`
- **THEN** the endpoint MUST return HTTP status 200 (OK) with a `Healthy` payload regardless of Discord Gateway connectivity state

#### Scenario: Uncached real-time readiness transition on disconnect
- **GIVEN** `/health` returned HTTP 200 (OK) while the bot was ready
- **WHEN** the Discord Gateway disconnects and an immediate HTTP GET request is received at `/health`
- **THEN** the endpoint MUST immediately return HTTP status 503 (Service Unavailable) without serving a stale cached 200 response

#### Scenario: Bounded request timeout on stalled health check
- **GIVEN** a dependent readiness check hangs beyond 5 seconds
- **WHEN** an HTTP GET request is received at `/health`
- **THEN** the request MUST be aborted by the 5-second timeout policy rather than hanging indefinitely
