# hoyolab-mock-mode Specification

## Purpose

Enables deterministic non-production HoYoLAB HTTP mocking for `MainApp`, `MatchTracker`, and `InternalApi` so E2E and staging tests can exercise HoYoLAB commands, report triggers, and match-tracking workers without live HoYoLAB credentials, while forwarding real user tokens untouched.

## Requirements

### Requirement: Non-Production Guard for HoYoLAB Mock Mode
The HoYoLAB mock HTTP handler SHALL only be active when the host environment is not `Production` and `HoyolabMock:Enabled` is `true`.

#### Scenario: Mock handler disabled in Production regardless of configuration
- **GIVEN** the application runs with `ASPNETCORE_ENVIRONMENT=Production` and `HoyolabMock:Enabled=true`
- **WHEN** `MainApp`, `MatchTracker`, or `InternalApi` resolves HoYoLAB HTTP clients
- **THEN** the mock delegating handler MUST NOT intercept or short-circuit any HoYoLAB HTTP requests

#### Scenario: Mock handler active in non-Production when enabled
- **GIVEN** the application runs in `Development` or `Staging` with `HoyolabMock:Enabled=true`
- **WHEN** `MainApp`, `MatchTracker`, or `InternalApi` executes HoYoLAB HTTP requests
- **THEN** the mock handler SHALL inspect outbound requests before network dispatch

### Requirement: Selective Interception of Mock Tokens vs Real Tokens
When active, the mock handler SHALL intercept requests carrying configured mock-token cookies or mock login credentials and pass requests using real `/hoyolab add` tokens through to live HoYoLAB endpoints.

#### Scenario: Request carrying mock-token cookie returns synthetic HoYoLAB payload
- **GIVEN** `HoyolabMock:Enabled=true` in a non-Production environment and an outbound HoYoLAB request carries the configured mock token cookie
- **WHEN** `MainApp`, `MatchTracker`, or `InternalApi` queries HoYoLAB endpoints (`getGameRecordCard`, `gcg/basicInfo`, `gcg/cardList`, `gcg/deckList`, `gcg/matchList`, or card dictionary endpoints)
- **THEN** the mock handler SHALL return deterministic valid HoYoLAB JSON responses (`retcode: 0`) without calling external HoYoLAB servers

#### Scenario: Request carrying real HoYoLAB token bypasses mock response
- **GIVEN** `HoyolabMock:Enabled=true` in a non-Production environment and a user linked a real account via `/hoyolab add`
- **WHEN** `MainApp`, `MatchTracker`, or `InternalApi` sends an outbound request with that real token cookie
- **THEN** the mock handler SHALL forward the request to the inner HTTP handler untouched
