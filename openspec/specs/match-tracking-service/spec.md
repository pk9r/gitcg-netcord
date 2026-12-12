# match-tracking-service Specification

## Purpose

Runs periodic Genshin Impact Genius Invokation TCG match polling and direct Discord REST notification delivery in a standalone service isolated from the interactive Discord Gateway bot lifecycle and release cadence.

## Requirements

### Requirement: Independent periodic polling and direct REST delivery
The tracking service SHALL execute periodic match polling and deliver English Discord match notifications (with rendered Skia match-card images and fallback structured text embeds) directly via Discord REST without maintaining a Discord Gateway connection or requiring the interactive bot process to be online.

#### Scenario: Interactive bot is offline during a polling cycle
- **GIVEN** the interactive Discord bot service is stopped or restarting for an update while the tracking service, database, and cache remain running
- **WHEN** a tracking-enabled HoYoLAB account completes a new match and the polling interval elapses
- **THEN** the tracking service SHALL detect the new match, persist it to the shared database, and deliver the English match notification (including Skia match-card image when rendering succeeds, plus Current Streak and Today's W-L context) directly via Discord REST without failing or deferring until the bot reconnects

#### Scenario: Application emoji lookup fails during delivery
- **GIVEN** the tracking service cannot retrieve Discord application emojis during a polling cycle
- **WHEN** a new match notification is built and delivered
- **THEN** the tracking service SHALL fall back to placeholder icons when text fallback is needed and still deliver the match notification to active destinations

#### Scenario: Skia match-card rendering fails during delivery
- **GIVEN** match-card Skia rendering throws or is unavailable during a polling cycle
- **WHEN** a new match notification is built and delivered
- **THEN** the tracking service SHALL fall back to a structured English text embed and still deliver the match notification to active destinations

#### Scenario: Destination returns Forbidden or NotFound during direct REST delivery
- **GIVEN** a tracking-enabled account has an active DM, approved guild thread, or approved direct guild channel destination that becomes inaccessible (HTTP 403 Forbidden or HTTP 404 NotFound)
- **WHEN** the tracking service attempts direct REST delivery to that destination
- **THEN** the tracking service SHALL disable that destination in the shared database while continuing delivery to any remaining active destinations

### Requirement: Gateway-free Discord token and OpenBao configuration validation
The tracking service SHALL load optional OpenBao KV v2 secrets at startup and validate that a non-empty Discord bot token is configured before starting background polling, failing fast if secrets are invalid.

#### Scenario: Tracking service starts with valid OpenBao and Discord token
- **GIVEN** valid OpenBao credentials or local configuration providing `Discord:Token` and database/cache connection settings
- **WHEN** the tracking service starts
- **THEN** it SHALL initialize configuration, resolve the bot application identity without opening a Gateway session, and begin periodic match polling

#### Scenario: Tracking service starts without Discord token
- **GIVEN** `Discord:Token` is missing or empty after configuration and OpenBao loading
- **WHEN** the tracking service starts
- **THEN** it MUST fail fast with a startup validation error rather than running polling cycles that cannot deliver notifications

#### Scenario: Tracking service starts with invalid OpenBao credentials
- **GIVEN** an OpenBao endpoint is configured with incomplete AppRole credentials or an unreachable endpoint
- **WHEN** the tracking service initializes configuration
- **THEN** it MUST fail fast at startup without falling back to unauthenticated operation

### Requirement: Standalone readiness and liveness HTTP probes
The tracking service SHALL expose unredirected HTTP `/health` readiness and `/alive` liveness endpoints backed by database and cache health checks without exposing Discord command or administrative trigger endpoints.

#### Scenario: Readiness probe succeeds when database and cache are reachable
- **GIVEN** the tracking service is running and both PostgreSQL and Redis dependencies are healthy
- **WHEN** an HTTP GET request is sent to `http://127.0.0.1:8080/health`
- **THEN** the service SHALL respond directly over HTTP (without TLS redirection) with status 200 OK

#### Scenario: Readiness probe fails when database or cache is unavailable
- **GIVEN** the tracking service process is alive while PostgreSQL or Redis is unreachable
- **WHEN** an HTTP GET request is sent to `/health` and `/alive`
- **THEN** `/health` SHALL return an unhealthy status (503 Service Unavailable) while `/alive` continues returning 200 OK

#### Scenario: Unauthorized or unexposed control routes on tracking service
- **GIVEN** the tracking service is listening for local health probes
- **WHEN** a client requests `/api/reports/daily/trigger` or other bot-only endpoints on the tracking service host
- **THEN** the tracking service SHALL NOT expose those endpoints (returning 404 Not Found)

### Requirement: Independent container packaging and release cadence
The tracking service SHALL be packaged in its own container image (including its Skia rendering dependencies) with a native HTTP `/health` probe and released independently from the interactive bot image so bot feature releases do not rebuild or restart the tracking container.

#### Scenario: Interactive bot release tag is pushed
- **GIVEN** a new bot release tag matching `release-v*` is pushed
- **WHEN** the release automation executes
- **THEN** only the interactive bot container image SHALL be built and published, leaving the tracking service image untouched

#### Scenario: Tracking service release tag is pushed
- **GIVEN** a tracking service release tag matching `tracker-v*` is pushed
- **WHEN** the release automation executes
- **THEN** the tracking service container image SHALL be built from its own Dockerfile (including `GitcgSkia` and `GitcgSharp.Shared` dependencies) with an HTTP `/health` `HEALTHCHECK` and published independently
