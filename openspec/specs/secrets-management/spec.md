# Secrets Management Specification

## Purpose

Enables secure, low-latency configuration and secret retrieval from external OpenBao / HashiCorp Vault KV v2 secret engines into ASP.NET Core IConfiguration during application bootstrapping.

## Requirements

### Requirement: OpenBao KV v2 Secret Retrieval at Bootstrapping
The application SHALL retrieve configuration secrets from an external OpenBao KV v2 secrets engine during bootstrapping and populate them into the application configuration root before service container construction.

#### Scenario: Successful secret retrieval from OpenBao
- **GIVEN** a valid OpenBao endpoint and valid authentication credentials (AppRole credentials or an authentication token) are configured
- **WHEN** the application initializes configuration providers at startup
- **THEN** all key-value secrets under the specified secret path SHALL be populated into IConfiguration with hierarchical key delimiters

#### Scenario: Missing OpenBao endpoint configuration
- **GIVEN** neither `OPENBAO_ADDR` nor `VAULT_ADDR` is provided in the environment or user secrets
- **WHEN** the application starts up
- **THEN** the OpenBao provider SHALL bypass remote secret retrieval without failing host bootstrapping

#### Scenario: Missing OpenBao authentication credentials
- **GIVEN** `OPENBAO_ADDR` (or `VAULT_ADDR`) is provided but neither complete AppRole credentials nor a static token (`OPENBAO_TOKEN` / `VAULT_TOKEN`) are configured
- **WHEN** the application starts up
- **THEN** the OpenBao provider SHALL bypass remote secret retrieval without failing host bootstrapping

#### Scenario: Invalid OpenBao credentials or unreachable endpoint
- **GIVEN** an OpenBao endpoint and authentication credentials are configured but the endpoint is unreachable or authentication fails
- **WHEN** the application attempts to retrieve secrets during startup
- **THEN** the provider MUST fail fast by throwing an InvalidOperationException with connection details to prevent operating in an indeterminate state

### Requirement: OpenBao AppRole Authentication
The application SHALL support authenticating to OpenBao using AppRole credentials (`role_id` and `secret_id`) from environment variables or local user secrets, taking precedence over a static token when both are configured.

#### Scenario: Successful authentication via AppRole
- **GIVEN** `OPENBAO_ADDR` (or `VAULT_ADDR`), `OPENBAO_ROLE_ID` (or `VAULT_ROLE_ID`), and `OPENBAO_SECRET_ID` (or `VAULT_SECRET_ID`) are configured
- **WHEN** the application initializes configuration providers at startup
- **THEN** the provider SHALL authenticate via the AppRole login endpoint using the configured credentials and read secrets from the KV v2 engine

#### Scenario: Custom AppRole mount point routing
- **GIVEN** `OPENBAO_APPROLE_MOUNT` or `VAULT_APPROLE_MOUNT` is configured alongside valid AppRole credentials
- **WHEN** the OpenBao configuration provider performs AppRole login
- **THEN** the login request SHALL target the configured AppRole mount point instead of the default `approle` mount

#### Scenario: AppRole takes precedence over static token
- **GIVEN** both valid AppRole credentials and a static `OPENBAO_TOKEN` (including an expired or revoked token) are present in configuration
- **WHEN** the application initializes the OpenBao configuration provider
- **THEN** the provider SHALL authenticate with AppRole and ignore the static token

#### Scenario: Incomplete AppRole credentials fail fast
- **GIVEN** `OPENBAO_ADDR` is configured and only one of `OPENBAO_ROLE_ID` or `OPENBAO_SECRET_ID` is provided without a fallback static token
- **WHEN** the application initializes the OpenBao configuration provider
- **THEN** the provider MUST fail fast by throwing an InvalidOperationException identifying the missing AppRole credential

#### Scenario: Incomplete AppRole credentials do not silently downgrade to static token
- **GIVEN** `OPENBAO_ADDR`, `OPENBAO_TOKEN`, and only one of `OPENBAO_ROLE_ID` or `OPENBAO_SECRET_ID` are configured
- **WHEN** the application initializes the OpenBao configuration provider
- **THEN** the provider MUST fail fast with an InvalidOperationException instead of silently falling back to the static token

### Requirement: OpenBao Request Timeout and Auth Failure Diagnostics
The OpenBao configuration provider SHALL bound remote OpenBao calls with a 5-second request timeout and surface actionable error context when authentication or authorization fails.

#### Scenario: Bounded request timeout when OpenBao hangs
- **GIVEN** an OpenBao endpoint is configured and does not respond within 5 seconds
- **WHEN** the application attempts to authenticate or read secrets during startup
- **THEN** the request SHALL time out after 5 seconds and throw an InvalidOperationException containing endpoint and mount context

#### Scenario: Actionable error on permission denied or invalid credentials
- **GIVEN** OpenBao responds with a `403` permission denied or invalid credential error during AppRole login or KV v2 secret read
- **WHEN** the OpenBao configuration provider handles the failure
- **THEN** the thrown InvalidOperationException MUST include the authentication mode used (AppRole or Token), the target endpoint, mount, path, namespace, and remediation guidance without exposing secret values

### Requirement: OpenBao Namespace and Secret Engine Routing
The system SHALL dispatch requests with optional OpenBao namespace headers and route secret lookups to configured engine mount paths.

#### Scenario: Namespace header dispatch
- **GIVEN** an OpenBao namespace is configured (e.g. via `OPENBAO_NAMESPACE` or `VAULT_NAMESPACE`)
- **WHEN** an HTTP request is made to the OpenBao server
- **THEN** the request MUST contain the `X-Vault-Namespace` header with the configured namespace value

#### Scenario: Configured secret engine mount point
- **GIVEN** `OPENBAO_MOUNT` or `VAULT_MOUNT` is configured in user secrets or environment variables
- **WHEN** the OpenBao configuration provider initializes
- **THEN** the secret engine mount path SHALL use the configured mount point value

#### Scenario: Default secret engine mount point
- **GIVEN** neither `OPENBAO_MOUNT` nor `VAULT_MOUNT` is configured
- **WHEN** the OpenBao configuration provider initializes
- **THEN** the secret engine mount path SHALL default to `secret` and the secret path SHALL default to `bot`

### Requirement: External Configuration Binding Without Project JSON
The system SHALL resolve OpenBao connection parameters exclusively from environment variables or local user secrets, keeping committed project JSON files free of infrastructure secrets.

#### Scenario: Parameter resolution from environment variables
- **GIVEN** `OPENBAO_ADDR` and `OPENBAO_TOKEN` are set in the operating system environment
- **WHEN** the configuration builder executes
- **THEN** the OpenBao options SHALL bind directly from environment variables without requiring entries in `appsettings.json` or `appsettings.Development.json`
