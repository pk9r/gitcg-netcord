# Design

## Context

See [proposal.md](proposal.md) for motivation and [specs/](specs/) for behavioral requirements.

Key architectural facts observed in the current repository:
- `MainApp`, `MatchTracker`, and `InternalApi` all call `builder.Configuration.AddOpenBaoConfiguration()` and `builder.Configuration.ValidateDiscordConfiguration()` at startup, and share `<UserSecretsId>gitcg-netcord</UserSecretsId>`.
- `OpenBaoConfigurationExtensions.AddOpenBaoConfiguration()` already skips remote secret loading (`Optional = true`) whenever `OPENBAO_ADDR` / `VAULT_ADDR` is omitted.
- `StartupValidationExtensions.ValidateDiscordConfiguration(IConfiguration)` currently fails fast on missing `Discord:Token` unconditionally (verified by `StartupValidationTests`).
- `HoyolabHttpClientService` acquires clients from `IHttpClientFactory` (`"HoyolabHttpClient"` and typed `HoyolabHttpClientService`) and sends user credentials via `Cookie: ltuid_v2={HoyolabUserId}; ltoken_v2={Token}`.
- `MainApp`, `MatchTracker`, and `InternalApi` all register HoYoLAB client services via `CoreServiceCollectionExtensions.AddHoyolabCoreServices()`.
- Application startup strictly avoids runtime migrations (`Database.Migrate()` / `EnsureCreated()`); all schema changes go through `dotnet ef` with `--project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`.
- `MainApp/Program.cs` configures `UseForwardedHeaders()` (`XForwardedFor | XForwardedProto`), Blazor Interactive Server (`/_blazor`), and rate limiting (`"hoyolab-web-auth"`), while issues #52 and #54 target containerized HAProxy reverse-proxy integration.

## Goals / Non-Goals

**Goals:**
- Provide a single-command `docker-compose.e2e.yml` stack (`postgres`, `redis`, `db-migrate`, `db-seed`, `main`, `match-tracker`, `internal-api`, `haproxy`) supporting both **Dev** (no OpenBao required; optional headless mode without Discord token) and **Staging** (OpenBao configured for `Discord:Token` and shared secrets).
- Keep `Production` completely isolated from synthetic data, mock HTTP interception, and headless startup via strict `!IsProduction()` / `IsDevelopment()` host-environment guards.
- Allow real HoYoLAB accounts (`/hoyolab add`) and mocked dev accounts to coexist in the same non-Production instance without modifying slash-command or processor business logic.
- Reuse existing `ServiceDefaults` health endpoints (`/health`, `/alive`) for container readiness/dependency ordering and leave `src/AppHost/AppHost.cs` untouched for IDE-based Aspire debugging.

**Non-Goals:**
- Adding a `.devcontainer/` IDE definition (deferred; focus is the containerized E2E/Staging stack).
- Replacing Aspire `AppHost` for day-to-day local code/debug workflows (Aspire AppHost and `docker-compose.e2e.yml` complement each other).
- Implementing the #52 `ForwardedHeadersOptions` CIDR fix itself (handled under #52; this stack provides the HAProxy test harness to verify #52 and #54 E2E).

## Decisions

### 1. Environment-Aware Credential Loading: Dev (No OpenBao) vs. Staging (OpenBao)
- **Choice**:
  - **Staging (`ASPNETCORE_ENVIRONMENT=Staging`)**: Requires OpenBao (`OPENBAO_ADDR`, AppRole or Token, mount, path, namespace) via untracked `.env` so `Discord:Token` and staging secrets are pulled at startup without storing raw tokens in `.env`.
  - **Dev (`ASPNETCORE_ENVIRONMENT=Development`)**: Does **not** require OpenBao (`OPENBAO_*` left unset, causing `OpenBaoConfigurationProvider` to no-op). Developers can either:
    1. Provide `Discord__Token` directly in `.env` or `dotnet user-secrets` to run the full Discord bot, **or**
    2. Set `Discord:AllowHeadlessInDevelopment=true` (`Discord__AllowHeadlessInDevelopment=true`) with an empty `Discord__Token` to run `MainApp`, `MatchTracker`, and `InternalApi` in headless Dev mode (testing PostgreSQL, Redis, EF migrations, `/auth/hoyolab`, HAProxy, and OpenAPI/Scalar without a Discord bot token).
- **Implementation**: Preserve `ValidateDiscordConfiguration(IConfiguration)` unchanged (so existing `StartupValidationTests` continue passing) and add `ValidateDiscordConfiguration(IConfiguration, IHostEnvironment)` + `IsHeadlessDevelopmentMode(IConfiguration, IHostEnvironment)` in `StartupValidationExtensions`:
  - Returns `true` ONLY when `environment.IsDevelopment() && configuration.GetValue<bool>("Discord:AllowHeadlessInDevelopment") && string.IsNullOrWhiteSpace(token)`.
  - In `Staging` or `Production`, missing `Discord:Token` always fails fast.
  - When headless Dev mode is active: `MainApp` skips `AddNetCordServices()` / `AddDiscordBotModules()` (still registering Blazor/HTTP/DB/Redis/HoYoLAB services and leaving `/health` dependent only on PostgreSQL/Redis rather than a disabled Discord Gateway), while `MatchTracker` and `InternalApi` skip `AddDiscordRest` / `MatchTrackingWorker` so all containers stay healthy.
- **Alternative considered**: Silently skipping `ValidateDiscordConfiguration()` whenever `IsDevelopment()` is true without an opt-in flag. Rejected because `bot-readiness-monitoring` specifies fail-fast validation on accidental missing tokens; requiring `Discord:AllowHeadlessInDevelopment=true` makes headless Dev explicit while still allowing Dev without OpenBao.

### 2. HoYoLAB Mock via `DelegatingHandler` on `HoyolabHttpClient`
- **Choice**: Add `HoyolabMockOptions` (bound to `"HoyolabMock"`) and `MockHoyolabDelegatingHandler : DelegatingHandler` in `src/HoyolabHttpClient`, registered via `AddHoyolabHttpClient()` / `AddHoyolabCoreServices()` **only** when `IHostEnvironment` is non-Production (`!IsProduction()`) and `HoyolabMock:Enabled == true`.
- **Interception contract**: Inspect the outgoing request's `Cookie` header for `ltoken_v2=<MockToken>` (default mock token e.g. `dev-mock-token`).
  - Matching requests targeting `gcg/basicInfo`, `gcg/matchList`, `gcg/cardList`, `gcg/deckList`, or `getGameRecordCard` return `200 OK` JSON payloads matching the `HoyolabResponseBase<T>` contracts.
  - Non-matching requests (real user tokens or `DefaultAuthorize` requests for card/action definitions or card-code encode/decode) pass through via `base.SendAsync(...)`.
- **Rationale**: Plugging in at the `HttpMessageHandler` boundary protects `CardSlashCommand`, `TcgSlashCommand`, `MatchTrackingProcessor`, and `DailySnapshotProcessor` from test-only conditionals, works identically across `MainApp`, `MatchTracker`, and `InternalApi`, and is impossible to trigger in `Production` because the handler is not even registered into `IHttpClientBuilder` when `IsProduction()` is true.

### 3. Synthetic Data Alignment Between `DevSeeder` and `HoyolabMock`
- **Choice**: Share a deterministic synthetic dataset definition (card IDs, names, elements, `CardType`, icon URLs, baseline win/use counts, and sample matches) in `GitcgNetCord.Core` (or `HoyolabHttpClient` mock data + `Core` seeder) so `HoyolabMock`'s live `GcgCardList` totals are **greater than or equal to** the latest seeded `CardSnapshot` totals.
- **Why**: `CardStatsCalculator` computes deltas (`Live - StartSnapshot` or `EndSnapshot - StartSnapshot`). Ensuring synthetic live `GcgCardList` counts exceed the most recent `Daily` snapshot guarantees `/card` (both `to: Present` and `from -> to` ranges) renders positive deltas, valid win rates, and non-empty charts.
- **SkiaSharp safety**: All card icons referenced in mock responses use real HoYoLAB card metadata or safe fallback URLs already handled gracefully by `GitcgSkia`'s `SKBitmap` / `SKCanvas` / `SKPaint` disposal paths; no SkiaSharp native object lifecycle changes are required.

### 4. Explicit CLI Seeder (`--seed`) & Compose `db-seed` Job
- **Choice**: Add an explicit `--seed` command branch in `src/GitcgNetCord.MainApp/Program.cs` (invoked before `builder.Build().Run()` web/Discord startup) backed by a `DevStatsSeeder` service in `GitcgNetCord.Core`:
  1. Verify `!environment.IsProduction()`; fail fast with non-zero exit code if `Production`.
  2. Resolve target `DiscordUserId` from `--discord-user-id` CLI arg -> `DevSeed:DiscordUserId` config -> Discord REST `GetCurrentApplicationAsync()` (`Owner.Id` or `Team.OwnerUserId`) when `Discord:Token` is present -> deterministic placeholder ID (`100000000000000001`) in offline `Development` mode when no `Discord:Token` is configured.
  3. Upsert `DiscordUser`, deterministic mock `HoyolabAccount` (`GameRoleId = "800000001"`, `Region = "os_asia"`, `Token = <MockToken>`, `IsDailySnapshotEnabled = true`, `IsMatchTrackingEnabled = true`), and `ActiveHoyolabAccount`.
  4. Upsert `GameVersions` (e.g., 3 sequential versions), ~14 days of `CardSnapshots` (`Version`, `Daily`, `UserCustom`), and ~30 `TrackedMatches` across `"Matching Mode"`, `"Arena of Champions"`, and `"Teammate Invitation"`.
- **Docker Compose integration**:
  - `db-migrate` service builds from a `migrator` target (or SDK stage) running `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` (or an `efbundle` executable generated at build time) against `postgres` once `postgres` passes `pg_isready`. Application containers never run migrations at startup.
  - `db-seed` service runs `MainApp` with `--seed` (no Gateway/Kestrel started) when `DEV_SEED_ENABLED=true`, and exits `0` immediately as a no-op when `DEV_SEED_ENABLED=false`.
  - `main`, `match-tracker`, and `internal-api` declare `depends_on` with `condition: service_completed_successfully` on `db-migrate` and `db-seed`, and `condition: service_healthy` on `postgres` and `redis`.

### 5. HAProxy Reverse Proxy & Self-Signed TLS in `docker-compose.e2e.yml`
- **Choice**: Include an `haproxy` service (`haproxy:3.1-alpine` or `3.0-alpine`) configured via `deploy/e2e/haproxy.cfg`:
  - Listens on HTTP (`8080`) and HTTPS (`8443`) using a locally generated self-signed PEM certificate (`deploy/e2e/certs/localhost.pem`, generated via `scripts/generate-e2e-cert.ps1` / container fallback if absent).
  - Sets `X-Forwarded-For` (`option forwardfor`) and `X-Forwarded-Proto` (`http` / `https`), and forwards `Upgrade` / `Connection: upgrade` for `/_blazor`.
  - Allows `/auth/hoyolab`, `/_blazor`, `/_framework/`, `/_content/`, `/js/`, `*.css`, `*.json`, `/Error`, and returns `403`/`404` for `/health`, `/alive`, `/api/`, and `/` (matching #54's allowlist model).

## Risks / Trade-offs

- **Risk**: Developer runs `docker-compose.e2e.yml` in `Staging` with an OpenBao path that includes production `ConnectionStrings:*`, overriding Compose's `postgres`/`redis` connection strings.
  → **Mitigation**: Document in `.env.e2e.example` that any Staging OpenBao path used with Compose MUST omit `ConnectionStrings:*` (verified for `mualani-tcg-bot/bot`), while `Dev` mode omits OpenBao altogether.
- **Risk**: Developer forgets to set `Discord:Token` in `Development` and hits headless mode unexpectedly.
  → **Mitigation**: Headless mode requires explicit `Discord:AllowHeadlessInDevelopment=true` (otherwise `ValidateDiscordConfiguration` fails fast as usual) and logs a clear startup warning indicating Discord Gateway is disabled.
- **Risk**: `HoyolabMock` card IDs or image URLs drift from real HoYoLAB card metadata, causing SkiaSharp icon download warnings.
  → **Mitigation**: Use valid Genshin Impact TCG card IDs (matching `CardStatsRenderFixtures.cs` / real card IDs) and optionally enrich mock card icons from `DefaultAuthorize` (`GetCardRolesAsync`/`GetCardActionsAsync`) in memory with deterministic fallback.
- **Risk**: Self-signed cert or `.env` containing OpenBao/Discord tokens gets committed accidentally.
  → **Mitigation**: Add `.env`, `.env.e2e`, and `deploy/e2e/certs/` to `.gitignore` before generating local credentials or certificates, while committing only `.env.e2e.example`.
