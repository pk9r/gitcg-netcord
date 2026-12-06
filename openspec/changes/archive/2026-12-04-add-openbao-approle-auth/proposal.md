# Proposal

## Why

The application currently authenticates to OpenBao exclusively with a static `OPENBAO_TOKEN` (`TokenAuthMethodInfo`). When developers obtain tokens via OIDC login on the OpenBao Web UI, those tokens have a fixed 7-day TTL and carry personal user permissions, causing application startup to crash with `403 permission denied` once expired and posing the same expiration risk in production containers.

Adding OpenBao **AppRole** authentication allows the application to authenticate programmatically at startup using a dedicated role (`role_id` + `secret_id`) scoped strictly to reading the bot's KV v2 secrets, eliminating 7-day token expiration failures while preserving static token support as a fallback.

## What Changes

- **Add AppRole Authentication Support**: Extend `OpenBaoConfigurationOptions`, `OpenBaoConfigurationProvider`, and `OpenBaoConfigurationExtensions` to resolve `OPENBAO_ROLE_ID` / `VAULT_ROLE_ID` (`OpenBao:RoleId`), `OPENBAO_SECRET_ID` / `VAULT_SECRET_ID` (`OpenBao:SecretId`), and optional `OPENBAO_APPROLE_MOUNT` / `VAULT_APPROLE_MOUNT` (`OpenBao:AppRoleMountPoint`, defaulting to `approle`) and authenticate via `VaultSharp`'s `AppRoleAuthMethodInfo`.
- **Define Auth Precedence & Incomplete-Credential Guard**: Prioritize AppRole when both `RoleId` and `SecretId` are configured (ignoring stale `OPENBAO_TOKEN` values), retain `TokenAuthMethodInfo` as fallback when only `Token` is configured, and fail fast with an explicit configuration error if only one of `RoleId` or `SecretId` is provided.
- **Harden Startup Failure Diagnostics & Timeout**: Configure an explicit 5-second `VaultServiceTimeout` on `VaultClientSettings` and surface actionable error context when OpenBao returns `403 permission denied` (distinguishing AppRole login/policy errors from expired/invalid static tokens).
- **Add Unit Tests for OpenBao Configuration & Auth Selection**: Add automated unit tests covering auth mode selection, precedence, incomplete AppRole credential validation, environment/user-secret key precedence, and error formatting.

## Capabilities

### New Capabilities

### Modified Capabilities
- `secrets-management`: Add AppRole authentication (`OPENBAO_ROLE_ID`, `OPENBAO_SECRET_ID`, `OPENBAO_APPROLE_MOUNT`), auth precedence over static tokens, incomplete AppRole credential validation, timeout enforcement, and actionable authentication failure diagnostics.

## Impact

- **Affected Code**: `src/GitcgNetCord.MainApp/Configuration/OpenBaoConfigurationExtensions.cs`, new unit tests under `tests/GitcgNetCord.MainApp.Tests/Configuration/`.
- **Dependencies**: No new NuGet packages required (`VaultSharp` v1.17.5.1 already includes `AppRoleAuthMethodInfo`).
- **Infrastructure Requirements**: No new databases, caches, or Aspire AppHost resources are required. On the external OpenBao server (`bao.bantool.net`, namespace `pk9r`), the `approle` auth method must be enabled with an ACL policy granting `read` access to `<mount>/data/<path>` and an AppRole issued for dev/prod environments.
- **Deployment & Operations**: Local development (`.NET User Secrets`) and production containers (Docker/Portainer environment variables) can supply `OPENBAO_ROLE_ID` and `OPENBAO_SECRET_ID` instead of short-lived OIDC `OPENBAO_TOKEN` values, while existing `OPENBAO_TOKEN` deployments continue working during transition.
