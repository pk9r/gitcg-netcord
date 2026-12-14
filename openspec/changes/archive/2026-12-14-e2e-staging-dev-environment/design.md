# Design

## Context

See `proposal.md` for motivation. Key codebase and workstation constraints shaping this design:
- `src/` hosts `GitcgNetCord.MainApp`, `GitcgNetCord.MatchTracker`, and `GitcgNetCord.InternalApi` (plus shared `GitcgNetCord.Core`, `HoyolabHttpClient`, `GitcgSkia`, `GitcgSharp.Shared`, `ServiceDefaults`, `SharedUtils`, and `AppHost`).
- `MainApp/Program.cs`, `MatchTracker/Program.cs`, and `InternalApi/Program.cs` call `builder.Configuration.AddOpenBaoConfiguration()` **after** `WebApplication.CreateBuilder(args)`. Consequently, any key returned by OpenBao KV v2 overrides environment variables supplied by Docker Compose.
- EF Core migrations live in `GitcgNetCord.MainApp/Migrations` (`MigrationsAssembly("GitcgNetCord.MainApp")`), and project policy strictly forbids calling `Database.Migrate()` or `EnsureCreated()` at application startup.
- On the target staging workstation, Docker Engine (`29.7.0`) and Docker Compose (`v5.3.1`) run inside WSL2 (`Ubuntu 26.04 LTS`) alongside Tailscale, while OpenBao (`https://bao.bantool.net`, namespace `pk9r`) currently holds Prod secrets in `mualani-tcg-bot/bot` and `secret/gitcg-netcord`.

## Goals / Non-Goals

**Goals:**
- Provide a single reproducible `docker-compose.e2e.yml` stack supporting both **Staging** (OpenBao KV v2, real HoYoLAB by default, `DEV_SEED_ENABLED=false`) and **Development E2E** (no OpenBao required, optional headless bot, optional HoYoLAB mock & stats seeder), attaching only `main` to external `proxy_net` (`gitcg-main`) while keeping `internal-api` and `match-tracker` on the internal network only.
- Isolate Staging backing services (`postgres`, `redis`) on the internal Compose network without touching Prod OpenBao (`mualani-tcg-bot/bot`).
- Ensure `MainApp` handles `X-Forwarded-For`, `X-Forwarded-Proto`, and `/_blazor` WebSockets accurately behind the host-level `haproxy` stack over `proxy_net`.
- Remove hardcoded remote Postgres/Redis overrides from `src/AppHost/appsettings.Development.json`.

**Non-Goals:**
- Calling `Database.Migrate()` inside `MainApp` or `MatchTracker` startup.
- Migrating or deleting the active Prod OpenBao engine (`mualani-tcg-bot/bot`) as part of this change.
- Requiring Docker Desktop on Windows for Aspire `AppHost` when Staging runs via WSL2 Docker Compose.
- Exposing `InternalApi` or `/api/` publicly via the host-level HAProxy (remains internal-only on Compose `default` network).

## Decisions

### Decision 1: Separate `db-migrate` EF Core Bundle Container
- **Choice**: Add a dedicated Dockerfile build target/stage (or `Dockerfile.migrate`) that generates an EF Core migration bundle (`dotnet ef migrations bundle` targeting `src/GitcgNetCord.MainApp`) on `mcr.microsoft.com/dotnet/aspnet:11.0-alpine` (or `sdk` build stage + `aspnet` final stage) and executes `./efbundle --connection "$ConnectionStrings__gitcgnetcorddb"` as the `db-migrate` Compose service before `main` and `match-tracker` start (`depends_on: service_completed_successfully`).
- **Alternatives considered**:
  - Running `Database.Migrate()` in `MainApp` startup — rejected by `openspec/config.yaml` migration policy.
  - Running `dotnet ef database update` from a full SDK container at runtime — heavier image and ships source files into the Compose runtime.

### Decision 2: OpenBao Staging Path & Secret Precedence
- **Choice**: Consolidate Staging secrets under `OPENBAO_MOUNT=secret`, `OPENBAO_PATH=gitcg-netcord/staging`, `OPENBAO_NAMESPACE=pk9r` using AppRole credentials (`OPENBAO_ROLE_ID` + `OPENBAO_SECRET_ID`) with a read-only policy on `secret/data/gitcg-netcord/staging`. Store `Discord:Token`, `HoyolabHttpClientOptions:DefaultAuthorize:*`, and `OpenAiOptions:*` in OpenBao, and **omit** `ConnectionStrings:*` from `secret/gitcg-netcord/staging`.
- **Rationale**: Because `AddOpenBaoConfiguration()` runs after environment variables in `CreateBuilder(args)`, omitting `ConnectionStrings:*` from the Staging OpenBao path lets Docker Compose cleanly inject `Host=postgres;...` and `redis:6379` via `.env` without accidental overwrite or Prod cross-talk. Keeping `mualani-tcg-bot/bot` untouched guarantees zero impact on running Prod.
- **Alternatives considered**: Storing `Host=postgres` inside OpenBao — rejected because it couples OpenBao secrets to Compose internal hostnames and breaks portability across non-Compose runs.

### Decision 3: Host-Level HAProxy Reverse Proxy (`proxy_net`) + Forwarded Headers Trust
- **Choice**: Keep reverse proxy termination in a standalone host-level HAProxy stack (`/home/pk9r/haproxy` on the staging host, sharing `proxy_net` with `jellyfin` and `gitcg-main`) instead of embedding an `haproxy` container inside `docker-compose.e2e.yml`. In `docker-compose.e2e.yml`, attach only `main` to external `proxy_net` with alias `gitcg-main` (never publishing `main` ports to host interfaces). The host-level HAProxy listens on Tailnet/localhost (`100.64.0.33:80/443`, `127.0.0.1:80/443`), terminates TLS, denies `/health`, `/alive`, and `/api/` with HTTP `403` for the `tcg-staging.pk9r.dev` host, and forwards `/auth/hoyolab`, `/`, and `/_blazor` WebSockets to `gitcg-main:8080`. In `MainApp/Program.cs`, trust RFC1918/Docker bridge subnets in `ForwardedHeadersOptions` (with optional `ForwardedHeaders:TrustAllProxies`).
- **Rationale**: Separating the reverse proxy from `gitcg-netcord` allows shared port 80/443 host-based routing alongside other host services (`jellyfin`) without disrupting them during `gitcg-netcord` restarts. ASP.NET Core's default `ForwardedHeadersOptions` only trusts `127.0.0.1` and `::1`; trusting Docker bridge subnets ensures `X-Forwarded-Proto` and `X-Forwarded-For` from `proxy_net` are honored for #52 redirect/URL generation and #54 rate limiting (`hoyolab-web-auth`).

### Decision 4: Explicit `Discord:AllowHeadlessInDevelopment` Opt-In
- **Choice**: Extend `StartupValidationExtensions.ValidateDiscordConfiguration` to accept `IHostEnvironment` (keeping an overload or updating callers in `MainApp` and `InternalApi`; `MatchTracker` no longer requires a Discord token under v4.0.0 Redis Streams). Bypass missing `Discord:Token` **only** when `environment.IsDevelopment()` and `configuration.GetValue<bool>("Discord:AllowHeadlessInDevelopment")` is `true`. When headless mode is active in `MainApp` and `InternalApi`:
  - Skip `AddNetCordServices()`, `app.AddSlashCommand(...)`, and `app.AddDiscordBotModules()` in `MainApp`, and skip `AddDiscordRest(...)` in `InternalApi`.
  - Register no-op/headless stubs (`AddHeadlessDailyReportCoreServices()` in `Core`, `IHoyolabLinkNotifier`, `IMatchNotificationSender`, `BotOperatorAuthorizationService`) so `/auth/hoyolab`, `/dashboard`, and `/api/reports/daily/trigger` remain functional without `GatewayClient` or `RestClient`.
  - Keep `DiscordBotHealthCheck` unregistered in headless mode so `/health` reports `Healthy` based on PostgreSQL and Redis readiness.
- **Alternatives considered**: Passing a fake token to NetCord Gateway — rejected because NetCord would spam reconnect errors and leave `/health` permanently `503`.

### Decision 5: `HoyolabMockOptions` & `MockHoyolabDelegatingHandler`
- **Choice**: Add `HoyolabMockOptions` (`Enabled`, `MockTokenPrefix` defaulting to `"mock-"`, `MockUid`, `MockRegion`) and `MockHoyolabDelegatingHandler` in `HoyolabHttpClient`. Register the handler on both `"HoyolabHttpClient"` and `HoyolabHttpClientService` in `AddHoyolabHttpClient(...)` only when `!environment.IsProduction()` and `HoyolabMock:Enabled=true`.
- **Selective Interception**: On each outbound request, inspect `Cookie` headers (for `ltoken_v2`/`ltoken`/`ltuid_v2` matching the mock prefix or configured mock cookie) and mock login/dictionary paths; return deterministic `retcode: 0` JSON payloads for mock requests while delegating all non-mock cookies to `base.SendAsync(...)` so real `/hoyolab add` tokens continue hitting live HoYoLAB endpoints.
- **Alternatives considered**: Replacing `HoyolabHttpClientService` with an interface mock — rejected because `HoyolabHttpClientService` is concrete across `Core`, `MainApp`, and `MatchTracker`, and a `DelegatingHandler` intercepts both `_httpClient` and `IHttpClientFactory.CreateClient("HoyolabHttpClient")` uniformly without breaking real tokens.

### Decision 6: `DevStatsSeeder` & `MainApp --seed` CLI Mode
- **Choice**: Detect `--seed` in `MainApp/Program.cs` before `builder.Build()` / `app.Run()`. If `builder.Environment.IsProduction()`, log an error and exit non-zero immediately. Otherwise register only Configuration + OpenBao + `AppDbContext` + `DevStatsSeeder` (plus optional Discord REST lookup if `Discord:Token` is present), run `DevStatsSeeder.SeedAsync(...)`, and exit `0`.
- **Idempotency & User Resolution**: Resolve target Discord user ID via `--discord-user-id` arg / `DevSeed:DiscordUserId` config -> Discord REST current application owner ID (when `Discord:Token` is non-empty) -> deterministic placeholder (`100000000000000001`) in offline `Development`. Upsert `DiscordUser`, mock `HoyolabAccount` (with `mock-` cookie token), `ActiveHoyolabAccount`, `GameVersion`s, ~14 days of `CardSnapshot`s (`Version`, `Daily`, `UserCustom`), and ~30 `TrackedMatch`es without duplicating existing records.
- **Composable Compose Flow**: `db-seed` service in `docker-compose.e2e.yml` invokes `MainApp --seed` only when `DEV_SEED_ENABLED=true` (exiting 0 immediately as a no-op when `false`), running after `db-migrate` and before `main`/`match-tracker`. Also requires `docker network create proxy_net` once on the Docker host before `docker compose -f docker-compose.e2e.yml up`.

### Decision 7: Aspire `AppHost` Config Hygiene
- **Choice**: Reset `src/AppHost/appsettings.Development.json` to standard logging configuration only (removing `AppBuilderOptions:UseRemotePostgres`, `AppBuilderOptions:UseRemoteRedis`, and static localhost `ConnectionStrings`), keeping `AppHost.cs` remote-override support intact for opt-in `user-secrets` or environment variables.

## Risks / Trade-offs

- `[Risk] MainApp services injected into Blazor pages or endpoints fail DI validation when AddNetCordServices() is skipped in headless Development mode` → **Mitigation**: Explicitly audit all services registered by `AddAppServices()` that depend on `GatewayClient`/`RestClient` (such as `DiscordHoyolabLinkNotifier`, `ApplicationEmojiCacheService`, `DiscordMatchNotificationSender`, `BotOperatorAuthorizationService`) and register safe headless no-op implementations or conditional guards, covered by a WebApplicationFactory/host-build unit test.
- `[Risk] Trusting forwarded headers from all proxies could allow IP spoofing if MainApp port 8080 is published directly` → **Mitigation**: Bind `main` only on Docker networks (`default` + `proxy_net` in `docker-compose.e2e.yml`, never publish `main` ports to `0.0.0.0`) and restrict `KnownIPNetworks` to private/Docker bridge CIDR ranges unless `ForwardedHeaders:TrustAllProxies` is explicitly enabled.
- `[Risk] OpenBao Staging path secret/gitcg-netcord/staging accidentally includes ConnectionStrings:*` → **Mitigation**: Document clearly in `.env.e2e.example` and verify during staging verification that `secret/gitcg-netcord/staging` contains only bot/API/HoYoLAB secrets.
