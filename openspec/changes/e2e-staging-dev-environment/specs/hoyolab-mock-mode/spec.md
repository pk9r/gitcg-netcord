# Spec Delta: HoYoLAB Mock Mode

## ADDED Requirements

### Requirement: Strict Non-Production Guardrail
The HoYoLAB mock mode MUST NEVER activate when the host environment is `Production`, even if mock configuration flags are present.

#### Scenario: Production environment ignores mock configuration
- **GIVEN** `ASPNETCORE_ENVIRONMENT=Production` and `HoyolabMock:Enabled=true`
- **WHEN** any service (`main`, `match-tracker`, or `internal-api`) initializes HoYoLAB HTTP services and sends a HoYoLAB request
- **THEN** mock interception MUST NOT be registered or executed, and all requests SHALL proceed directly to live HoYoLAB endpoints

### Requirement: Credential-Scoped Request Interception
When running in a non-Production environment (`Development` or `Staging`) with `HoyolabMock:Enabled=true`, the system SHALL intercept HoYoLAB HTTP requests whose authorization token matches the configured mock token and return deterministic synthetic JSON payloads, while forwarding all other requests (including real user tokens from `/hoyolab add` and `DefaultAuthorize`) to live HoYoLAB endpoints.

#### Scenario: Mock account invokes /card and /tcg
- **GIVEN** `HoyolabMock:Enabled=true` in `Staging` or `Development` and an active linked account carrying the configured mock token
- **WHEN** the user executes `/card` or `/tcg`
- **THEN** the system SHALL return consistent synthetic card statistics, player info, and card metadata so the command and SkiaSharp image rendering succeed without contacting upstream HoYoLAB

#### Scenario: Real linked account bypasses mock interception
- **GIVEN** `HoyolabMock:Enabled=true` in `Staging` or `Development` and a user adds or switches to a real HoYoLAB account via `/hoyolab add`
- **WHEN** the user executes `/card`, `/tcg`, or `/tcg-track enable`
- **THEN** requests carrying the real `ltoken_v2` cookie SHALL pass straight through to live `sg-act-public-api.hoyolab.com` endpoints

### Requirement: Multi-Service Consistency Across MatchTracker and InternalApi
When `HoyolabMock:Enabled=true` in a non-Production environment, `match-tracker` and `internal-api` SHALL also honor mock interception for mock accounts so periodic match polling and daily snapshot triggers function consistently without throwing HoYoLAB authentication errors.

#### Scenario: Periodic match polling on a mock account
- **GIVEN** `match-tracker` runs in `Staging` with `HoyolabMock:Enabled=true` and a seeded mock account has match tracking enabled
- **WHEN** a polling cycle executes for that account
- **THEN** the system SHALL receive a valid synthetic match list response and record or skip matches normally without failing on upstream HoYoLAB authentication
