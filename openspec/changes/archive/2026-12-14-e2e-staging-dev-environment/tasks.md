# Tasks

## 1. Aspire AppHost & Repository Hygiene

- [x] 1.1 Reset `src/AppHost/appsettings.Development.json` to logging-only defaults (removing `AppBuilderOptions:UseRemotePostgres`, `AppBuilderOptions:UseRemoteRedis`, and static localhost `ConnectionStrings`) and verify `dotnet build src/AppHost/AppHost.csproj` succeeds without warnings.
- [x] 1.2 Update `.gitignore` to ignore `.env*` (preserving `.env.e2e.example`), and verify `git status` keeps templates tracked while untracking `.env`.

## 2. Headless Development Guard & HoYoLAB Mock Handler

- [x] 2.1 Update `StartupValidationExtensions.ValidateDiscordConfiguration` in `src/GitcgNetCord.Core/Configuration/StartupValidationExtensions.cs` to accept `IHostEnvironment` and permit an empty `Discord:Token` only when `IsDevelopment()` and `Discord:AllowHeadlessInDevelopment=true`, then add and run xUnit tests in `tests/GitcgNetCord.MainApp.Tests` verifying `Development` opt-in vs `Staging`/`Production`/default fail-fast rejection.
- [x] 2.2 Implement `HoyolabMockOptions` and `MockHoyolabDelegatingHandler` in `src/HoyolabHttpClient` (strict `!IsProduction()` guard, selective interception of configured mock-token cookies across HoYoLAB endpoints, passthrough for real tokens) and wire it into `AddHoyolabHttpClient` for both `"HoyolabHttpClient"` and `HoyolabHttpClientService`.
- [x] 2.3 Add and run xUnit tests in `tests/GitcgNetCord.MainApp.Tests` verifying `MockHoyolabDelegatingHandler` intercepts mock cookies, passes real `/hoyolab add` cookies through to the inner handler, and remains inactive when `IsProduction()` is `true` even if `HoyolabMock:Enabled=true`.

## 3. MainApp Headless Wiring, Forwarded Headers, MatchTracker Wiring & Stats Seeder

- [x] 3.1 Wire `Discord:AllowHeadlessInDevelopment` in `src/GitcgNetCord.MainApp/Program.cs` and `Extensions.cs` so headless `Development` skips `AddNetCordServices()`/`AddDiscordBotModules()` while keeping Razor/API endpoints, DB/Redis `/health`, and no-op Discord-dependent stubs functional; verify with a host/integration xUnit test in `tests/GitcgNetCord.MainApp.Tests` (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`).
- [x] 3.2 Update `ForwardedHeadersOptions` in `src/GitcgNetCord.MainApp/Program.cs` to trust forwarded `X-Forwarded-For` and `X-Forwarded-Proto` headers from Docker bridge reverse proxies (`haproxy`), and add an xUnit test verifying `HttpContext.Request.Scheme` and `RemoteIpAddress` reflect proxy headers.
- [x] 3.3 Update `src/GitcgNetCord.MatchTracker/Program.cs` and `src/GitcgNetCord.InternalApi/Program.cs` to pass `IHostEnvironment` into HoYoLAB client registration (`HoyolabMock` support) and `InternalApi` Discord headless validation, and verify builds and tests succeed.
- [x] 3.4 Implement `DevStatsSeeder` and the explicit `--seed` (and optional `--discord-user-id`) CLI entrypoint in `src/GitcgNetCord.MainApp` (strict `!IsProduction()` guard, resolving target Discord user ID via CLI/config -> Discord REST app owner -> deterministic `Development` placeholder, idempotently seeding `DiscordUsers`, mock `HoyolabAccounts`, `ActiveHoyolabAccounts`, `GameVersions`, ~14 days of `CardSnapshots`, and ~30 `TrackedMatches`).
- [x] 3.5 Add and run xUnit tests in `tests/GitcgNetCord.MainApp.Tests` verifying `DevStatsSeeder` idempotency across repeated runs, deterministic offline user resolution, and `Production` guard rejection (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`).

## 4. Docker Compose E2E / Staging Stack & Reverse Proxy

- [x] 4.1 Create `.env.e2e.example` with separated `Development` and `Staging` sections (Staging configured for `OPENBAO_ADDR`, `OPENBAO_MOUNT=secret`, `OPENBAO_PATH=gitcg-netcord/staging`, `OPENBAO_NAMESPACE=pk9r`, `HoyolabMock__Enabled=false`, `DEV_SEED_ENABLED=false`) and verify `.env.e2e.example` contains zero real credentials.
- [x] 4.2 Add an EF Core migration bundle target (`src/GitcgNetCord.MainApp/Dockerfile.migrate` using `dotnet ef migrations bundle` against `--project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`, never runtime `Database.Migrate()`) and verify `docker compose -f docker-compose.e2e.yml build db-migrate` succeeds.
- [x] 4.3 Create `docker-compose.e2e.yml` orchestrating `postgres`, `redis`, `db-migrate`, conditional `db-seed`, `main`, `match-tracker`, and internal-only `internal-api` (attaching `main` to external `proxy_net` with alias `gitcg-main`, and without exposing `main` or `internal-api` directly on host ports), and validate configuration syntax with `docker compose -f docker-compose.e2e.yml config` in WSL2.

## 5. Workstation Staging Cutover & End-to-End Verification

- [x] 5.1 Run full scoped xUnit test suites (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` and `dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`) and verify all tests pass.
- [x] 5.2 Verify Staging prerequisites in WSL2 Ubuntu (remove legacy `postgresql-postgresql-1` and `redis-redis-1` containers, verify OpenBao `secret/gitcg-netcord/staging` has bot/API keys without `ConnectionStrings:*`, and set up shared host-level HAProxy on `proxy_net` for `tcg-staging.pk9r.dev` and `jellyfin.pk9r.dev`).
- [x] 5.3 Smoke-test both modes end-to-end via WSL2 `docker compose -f docker-compose.e2e.yml`: (a) `Development` headless mode with `HoyolabMock__Enabled=true` and `DEV_SEED_ENABLED=true`, and (b) `Staging` mode with OpenBao `secret/gitcg-netcord/staging`, verifying host-level HAProxy HTTP/HTTPS routing (`tcg-staging.pk9r.dev` `/`, `/auth/hoyolab`, `/_blazor`, and `403` on `/health`, `/alive`, `/api/`, plus `jellyfin.pk9r.dev`) and healthy `main`/`match-tracker` containers.

## Workflow follow-up

- Rotate/revoke the OpenBao token previously shared in chat and ensure Staging uses scoped AppRole credentials (`OPENBAO_ROLE_ID` / `OPENBAO_SECRET_ID`).
- Archive the change with `/openspec-archive-change` once implementation and staging verification are complete.
