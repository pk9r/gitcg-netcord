# Spec Delta

## MODIFIED Requirements

### Requirement: Readiness and Liveness Health Check Probes
The system SHALL expose HTTP health check endpoints at `/health` for readiness and `/alive` for liveness across all hosting environments, including `Development` and `Production`, without response caching and with a bounded 5-second request timeout. The `/health` endpoint MUST reflect the real-time bot readiness state as well as dependent service availability, returning HTTP 503 when unready and HTTP 200 when ready.

#### Scenario: Readiness probe while bot is connecting
- **GIVEN** the application is running in any environment (`Development` or `Production`) but the Discord bot is not yet ready
- **WHEN** an HTTP GET request is received at `/health`
- **THEN** the endpoint MUST return HTTP status 503 (Service Unavailable) with an `Unhealthy` payload describing that the Discord bot is connecting

#### Scenario: Readiness probe after bot is ready
- **GIVEN** the bot is connected and ready on Discord Gateway in any environment (`Development` or `Production`)
- **WHEN** an HTTP GET request is received at `/health`
- **THEN** the endpoint MUST return HTTP status 200 (OK) with a `Healthy` payload containing the bot username and latency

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

## ADDED Requirements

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
