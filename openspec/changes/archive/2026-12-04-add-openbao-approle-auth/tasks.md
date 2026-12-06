# Tasks

## 1. OpenBao Options Binding & Auth Selection

- [x] 1.1 Extend `OpenBaoConfigurationOptions` and `OpenBaoConfigurationExtensions.AddOpenBaoConfiguration()` in `src/GitcgNetCord.MainApp/Configuration/OpenBaoConfigurationExtensions.cs` to bind `RoleId` (`OPENBAO_ROLE_ID` / `VAULT_ROLE_ID` / `OpenBao:RoleId`), `SecretId` (`OPENBAO_SECRET_ID` / `VAULT_SECRET_ID` / `OpenBao:SecretId`), and `AppRoleMountPoint` (`OPENBAO_APPROLE_MOUNT` / `VAULT_APPROLE_MOUNT` / `OpenBao:AppRoleMountPoint`, default `"approle"`), setting `Optional` based on whether `Endpoint` and either complete AppRole credentials or `Token` are present; verify with unit tests in `tests/GitcgNetCord.MainApp.Tests/Configuration/OpenBaoConfigurationTests.cs` covering key precedence and defaults.
- [x] 1.2 Implement auth method resolution in `OpenBaoConfigurationProvider` (`src/GitcgNetCord.MainApp/Configuration/OpenBaoConfigurationExtensions.cs`) to prioritize `AppRoleAuthMethodInfo` when both `RoleId` and `SecretId` are set, fail fast with an `InvalidOperationException` when only one of `RoleId` or `SecretId` is provided (even if `Token` is also set), fall back to `TokenAuthMethodInfo` when only `Token` is set, and bypass loading when `Endpoint` or all credentials are absent; verify with unit tests covering all auth selection, precedence, incomplete-credential, and bypass cases.

## 2. Timeout Enforcement & Failure Diagnostics

- [x] 2.1 Configure `VaultServiceTimeout = TimeSpan.FromSeconds(5)` on `VaultClientSettings` and update `OpenBaoConfigurationProvider.Load()` exception wrapping in `src/GitcgNetCord.MainApp/Configuration/OpenBaoConfigurationExtensions.cs` to report the active auth mode (`AppRole` or `Token`), endpoint, mount, path, namespace, and actionable `403 permission denied` / credential remediation hints without exposing `RoleId`, `SecretId`, or `Token` values; verify with unit tests asserting `VaultServiceTimeout`, auth-mode-specific error messages, and absence of secret leakage.

## 3. Verification & OpenBao Operational Readiness

- [x] 3.1 Run the scoped xUnit test suite via `run-tests` (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`) and verify all tests in `GitcgNetCord.MainApp.Tests` build and pass with zero failures.
- [x] 3.2 Provision an AppRole (`gitcg-netcord`) with a read-only ACL policy on `mualani-tcg-bot/data/bot` in OpenBao (`https://bao.bantool.net`, namespace `pk9r`), configure `OPENBAO_ROLE_ID` and `OPENBAO_SECRET_ID` in local `.NET User Secrets` for `src/GitcgNetCord.MainApp`, and verify `MainApp` starts and becomes healthy via Aspire (`aspire resource main start` / `list_resources`).
