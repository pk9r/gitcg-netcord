# Spec Delta: Bot Readiness Monitoring

## MODIFIED Requirements

### Requirement: Fail-Fast Startup Validation on Missing Bot Credentials
The application SHALL fail fast with an `InvalidOperationException` when `Discord:Token` is null, empty, or whitespace, unless `Discord:AllowHeadlessInDevelopment` is `true` in `Development`.

#### Scenario: Missing or empty Discord token on startup
- **GIVEN** the application configuration lacks a valid `Discord:Token` value and either `Discord:AllowHeadlessInDevelopment` is not `true` or the host environment is not `Development`
- **WHEN** the application starts up
- **THEN** the application MUST abort immediately with an `InvalidOperationException` and the process exits with a non-zero exit code

#### Scenario: Headless Development startup without Discord token or OpenBao
- **GIVEN** `ASPNETCORE_ENVIRONMENT=Development`, `Discord:AllowHeadlessInDevelopment=true`, and `Discord:Token` is missing or empty
- **WHEN** `MainApp`, `MatchTracker`, or `InternalApi` starts up
- **THEN** the host SHALL bypass Discord Gateway and Discord REST bot initialization, keep HTTP/Blazor/DB/Redis endpoints active, and report `/health` readiness based on PostgreSQL and Redis without blocking on a disabled Discord Gateway

#### Scenario: Valid Discord token provided on startup
- **GIVEN** the application configuration contains a valid `Discord:Token` value
- **WHEN** the application starts up
- **THEN** the application SHALL proceed with host construction and start Discord Gateway/REST services normally even if `Discord:AllowHeadlessInDevelopment=true` is set
