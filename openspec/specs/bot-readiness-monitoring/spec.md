# bot-readiness-monitoring Specification

## Purpose

Provides comprehensive startup validation and real-time Discord Gateway health and readiness monitoring, enabling orchestration platforms like .NET Aspire to accurately determine application health.

## Requirements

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
- **WHEN** `MainApp` or `InternalApi` starts up
- **THEN** `MainApp` SHALL skip Discord Gateway startup and serve web and database endpoints normally, and `InternalApi` SHALL skip Discord REST registration while serving health and daily trigger endpoints normally

#### Scenario: Headless opt-in rejected in Staging and Production
- **GIVEN** the application runs in `Staging` or `Production` without `Discord:Token` and `Discord:AllowHeadlessInDevelopment` is `true`
- **WHEN** the application starts up
- **THEN** the application MUST still abort immediately with an `InvalidOperationException`

### Requirement: Bot Readiness State Tracking
The system SHALL track the live Discord Gateway connectivity and readiness lifecycle. The readiness tracker MUST remain unready during initialization and SHALL transition to ready after the Discord Gateway `READY` event is received or after a session resumption (`RESUMED`) completes.

#### Scenario: Initial state before Gateway handshake
- **GIVEN** the application has booted and Kestrel is listening
- **WHEN** the Discord Gateway connection handshake is in progress and `READY` has not yet fired
- **THEN** the readiness tracker MUST report that the bot is not ready

#### Scenario: Transition to ready upon Gateway READY event
- **GIVEN** the bot successfully establishes a WebSocket session with Discord Gateway
- **WHEN** the Gateway emits the `READY` event containing bot identity
- **THEN** the readiness tracker SHALL record the bot username, mark readiness as true, and capture gateway latency

#### Scenario: Gateway connection drop or disconnect
- **GIVEN** the bot was previously in a ready state
- **WHEN** the Discord Gateway connection drops or disconnects
- **THEN** the readiness tracker SHALL update readiness to false until reconnection and session resumption complete

#### Scenario: Transition to ready upon Gateway session resumption
- **GIVEN** the bot was marked unready due to a Gateway connection drop or disconnect
- **WHEN** the Discord Gateway session is successfully resumed and the Gateway emits the `RESUMED` event
- **THEN** the readiness tracker SHALL transition readiness to true, retaining the authenticated bot username and updating gateway latency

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

### Requirement: Plain HTTP Internal Serving Without Redirection
The web application SHALL serve HTTP requests directly without redirecting to HTTPS or emitting HSTS headers, allowing local container probes and reverse-proxied deployments to reach endpoints over plain HTTP while preserving optional HTTPS listener ports for local IDE debugging.

#### Scenario: Internal HTTP health probe without TLS redirection
- **GIVEN** the application is running in `Production` with or without an HTTPS port configured
- **WHEN** an HTTP GET request is sent to `http://127.0.0.1:8080/health`
- **THEN** the application MUST process the request directly and MUST NOT return an HTTP 307/308 redirect to HTTPS

#### Scenario: Local IDE HTTPS debugging remains supported
- **GIVEN** a developer launches the application with an HTTPS launch profile (`https` or `Container (Dockerfile)` with SSL)
- **WHEN** requests are sent to the configured HTTPS debugging endpoint
- **THEN** Kestrel MUST continue serving the HTTPS endpoint normally without interference

### Requirement: Container Image Readiness Health Check
The production container image SHALL define a native Docker `HEALTHCHECK` that periodically probes the local HTTP `/health` endpoint so container runtimes accurately reflect real-time bot, database, and cache readiness without publishing container ports externally.

#### Scenario: Container transitions to unhealthy on Gateway disconnect
- **GIVEN** the container is running in `Production` with no ports published externally and previously passed health checks
- **WHEN** the Discord Gateway connection drops and subsequent `HEALTHCHECK` probes to `http://127.0.0.1:8080/health` receive HTTP 503
- **THEN** the container runtime MUST mark the container health status as `unhealthy`

#### Scenario: Container startup grace period before reporting unhealthy
- **GIVEN** the container has just started and is loading configuration (including optional OpenBao secrets), connecting to dependencies, and completing the Discord Gateway `READY` handshake
- **WHEN** `HEALTHCHECK` probes run during the initial startup grace period (`--start-period`)
- **THEN** transient HTTP 503 responses MUST NOT mark the container `unhealthy` before the startup grace period expires
