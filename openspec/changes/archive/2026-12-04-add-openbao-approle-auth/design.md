# Design

## Context

See [proposal.md](proposal.md) for motivation. Currently, `OpenBaoConfigurationExtensions.AddOpenBaoConfiguration()` in `src/GitcgNetCord.MainApp/Configuration/OpenBaoConfigurationExtensions.cs` reads only `OPENBAO_TOKEN` / `VAULT_TOKEN` / `OpenBao:Token` and constructs a `TokenAuthMethodInfo`. Because development tokens are typically obtained via browser OIDC login (`auth/bantool/oidc/callback`, 7-day TTL), expired tokens cause an unhandled `VaultApiException` (`403 permission denied`) before host startup, and `VaultClientSettings` currently leaves `VaultServiceTimeout` at the 100-second `HttpClient` default.

`VaultSharp` v1.17.5.1 is already referenced and provides `AppRoleAuthMethodInfo` (which lazily posts `role_id` and `secret_id` to `v1/auth/{mountPoint}/login` on the first secret read and manages the resulting client token).

## Goals / Non-Goals

**Goals:**
- Support OpenBao AppRole authentication (`AppRoleAuthMethodInfo`) using environment variables and `.NET User Secrets` without adding NuGet dependencies or Aspire resources.
- Preserve backwards compatibility with `OPENBAO_TOKEN` (`TokenAuthMethodInfo`) while prioritizing AppRole when both are present.
- Reject partial AppRole configuration (`RoleId` without `SecretId` or vice versa) at startup so misconfigurations are caught immediately rather than silently falling back or sending an unauthenticated `secret_id`-less login.
- Apply an explicit 5-second `VaultServiceTimeout` and improve `403` / auth error diagnostics without leaking credentials (`RoleId`, `SecretId`, or `Token`).
- Make configuration binding and auth method selection unit-testable without hitting a live OpenBao server.

**Non-Goals:**
- Periodic background token renewal or dynamic secret leasing (secrets are still fetched once at startup).
- Removing static token support (`OPENBAO_TOKEN`) — kept as fallback for transition and short-lived operational scripts.
- Adding Aspire AppHost container orchestration for OpenBao (OpenBao remains external at `https://bao.bantool.net`).
- Changing downstream `IConfiguration` consumers (`ValidateDiscordConfiguration`, database/Redis bindings).

## Decisions

### Decision 1: Auth Method Selection and Precedence
- **Choice**: Extend `OpenBaoConfigurationOptions` with `RoleId`, `SecretId`, and `AppRoleMountPoint` (default `"approle"`). Resolve auth mode via a pure helper (e.g., `ResolveAuthMode` / `CreateAuthMethod`):
  1. If both `RoleId` and `SecretId` are non-whitespace → use `AppRoleAuthMethodInfo(options.AppRoleMountPoint, options.RoleId, options.SecretId)`.
  2. If exactly one of `RoleId` or `SecretId` is non-whitespace → throw `InvalidOperationException` immediately during `Load()`, even if `Token` is also set.
  3. Else if `Token` is non-whitespace → use `TokenAuthMethodInfo(options.Token)`.
  4. Else (no complete credentials or no `Endpoint`) → bypass remote loading (`Optional = true`).
- **Rationale**: Giving complete AppRole credentials precedence over `Token` ensures a leftover expired `OPENBAO_TOKEN` in a developer's local `secrets.json` does not break startup after switching to AppRole. Rejecting partial AppRole credentials prevents ambiguous silent fallback or unintended `bind_secret_id=false` logins.
- **Alternatives Considered**:
  - *Allow `RoleId` without `SecretId`*: Rejected because OpenBao's `bind_secret_id=true` default requires `secret_id`, and an omitted `SecretId` in env/user-secrets is almost always a configuration mistake.
  - *Require explicit `OPENBAO_AUTH_METHOD` selector*: Rejected to keep developer setup minimal; credential presence uniquely determines the method.

### Decision 2: Configuration Key Naming and Precedence
- **Choice**: Bind new options using the same precedence pattern already established in `AddOpenBaoConfiguration`:
  - `RoleId`: `OPENBAO_ROLE_ID` → `VAULT_ROLE_ID` → `OpenBao:RoleId`
  - `SecretId`: `OPENBAO_SECRET_ID` → `VAULT_SECRET_ID` → `OpenBao:SecretId`
  - `AppRoleMountPoint`: `OPENBAO_APPROLE_MOUNT` → `VAULT_APPROLE_MOUNT` → `OpenBao:AppRoleMountPoint` → `"approle"`
- **Rationale**: Matches `OPENBAO_ADDR` / `VAULT_ADDR` / `OpenBao:Endpoint` and `OPENBAO_MOUNT` / `VAULT_MOUNT` / `OpenBao:MountPoint` cleanly, with zero entries in committed `appsettings*.json` files.

### Decision 3: Timeout & Error Diagnostics
- **Choice**: Set `VaultServiceTimeout = TimeSpan.FromSeconds(5)` on `VaultClientSettings` (fulfilling the timeout design originally intended for startup resilience). Wrap exceptions in `OpenBaoConfigurationProvider.Load()` to include the auth mode (`AppRole` vs `Token`), `Endpoint`, `MountPoint`, `SecretPath`, `Namespace`, and targeted hints when `VaultApiException` indicates HTTP `403` / `permission denied` (e.g., checking AppRole `role_id`/`secret_id` and ACL policy on `<mount>/data/<path>` vs checking if `OPENBAO_TOKEN` expired). Never include `RoleId`, `SecretId`, or `Token` values in exception messages.
- **Rationale**: When `403 permission denied` happens at `Program.cs` before logging is initialized, the exception message is the primary diagnostic visible in Aspire console logs.

### Decision 4: Testability Seam for `OpenBaoConfigurationProvider`
- **Choice**: Keep `OpenBaoConfigurationProvider(OpenBaoConfigurationOptions options)` public API intact and introduce an internal/protected delegate or `IVaultClient` factory seam (or internal `CreateVaultClientSettings` / `CreateAuthMethod` + `BuildOptions(IConfiguration)` helpers) tested directly from `GitcgNetCord.MainApp.Tests` (adding `InternalsVisibleTo` or keeping non-secret option/auth-builder helpers testable).
- **Rationale**: Allows fast, deterministic xUnit tests for option binding, auth selection, partial AppRole validation, `VaultServiceTimeout`, and error formatting without requiring network calls to `bao.bantool.net`.

## Risks / Trade-offs

- **[Risk] Long-lived `SecretId` compromise** → *Mitigation*: Scope the OpenBao AppRole policy strictly to `capabilities = ["read"]` on `<mount>/data/<path>` (no write/admin permissions), and optionally apply `token_bound_cidrs` or periodic `secret_id` rotation in production without code changes.
- **[Risk] OpenBao server AppRole backend not yet enabled** → *Mitigation*: Keep `TokenAuthMethodInfo` fallback active so existing deployments continue working until AppRole is provisioned on `bao.bantool.net` (documented in Migration Plan below).
- **[Risk] Startup fails if `OPENBAO_ROLE_ID` is partially configured alongside an existing `OPENBAO_TOKEN`** → *Mitigation*: Intentional fail-fast guard with a clear message naming the missing key (`OPENBAO_SECRET_ID` or `OPENBAO_ROLE_ID`).

## Migration Plan

1. **OpenBao Server (`https://bao.bantool.net`, namespace `pk9r`)**:
   - Enable `approle` auth method in namespace `pk9r`.
   - Create ACL policy granting `read` on `mualani-tcg-bot/data/bot` (and equivalent prod mount/path).
   - Create AppRole (e.g., `gitcg-netcord-dev` / `gitcg-netcord-prod`) with `token_ttl=15m`, `token_max_ttl=1h`, `secret_id_ttl=0`, `secret_id_num_uses=0` (or configured rotation policy).
2. **Deploy Code**:
   - Update `OpenBaoConfigurationExtensions.cs` and verify all xUnit tests pass.
   - Existing `OPENBAO_TOKEN` environments continue to work unchanged.
3. **Switch Credentials**:
   - Local dev: run `dotnet user-secrets set "OPENBAO_ROLE_ID" "..."` and `dotnet user-secrets set "OPENBAO_SECRET_ID" "..."` (optionally remove `OPENBAO_TOKEN`).
   - Production (Docker/Portainer): supply `OPENBAO_ROLE_ID` and `OPENBAO_SECRET_ID` env vars and remove `OPENBAO_TOKEN`.
4. **Rollback**:
   - Remove `OPENBAO_ROLE_ID` / `OPENBAO_SECRET_ID` and restore a valid `OPENBAO_TOKEN` without rolling back code.
