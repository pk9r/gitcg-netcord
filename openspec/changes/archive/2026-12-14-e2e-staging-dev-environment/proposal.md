# Proposal

## Why

End-to-end (E2E) and staging verification of `GitcgNetCord` (including `#52` `/auth/hoyolab` and `#54` `/dashboard` behind a reverse proxy) is currently blocked on clean workstations and staging hosts by missing reproducible container orchestration, hardcoded local-dev Aspire remote overrides in `src/AppHost/appsettings.Development.json`, and three runtime gaps: secret/headless handling between `Development` and `Staging`, HoYoLAB API mocking for non-production testing, and seeded statistics data for freshly migrated databases. In addition, the v4.0.0 architecture splits runtime responsibilities across `MainApp`, `MatchTracker`, and `InternalApi`, and the target staging workstation runs Docker inside WSL2 Ubuntu alongside OpenBao (`secret/gitcg-netcord/staging`) and optional Tailscale access.

## What Changes

- Add an all-in-one Docker Compose stack (`docker-compose.e2e.yml`) supporting both **Staging** (OpenBao KV v2 at `secret/gitcg-netcord/staging`, real HoYoLAB by default, `DEV_SEED_ENABLED=false`) and **Development E2E** (no OpenBao required, optional headless bot or direct token, optional mock HoYoLAB and stats seeding) for `postgres`, `redis`, `db-migrate`, `db-seed`, `main`, `match-tracker`, and internal-only `internal-api`, attaching `main` to the shared external reverse-proxy network (`proxy_net` with alias `gitcg-main`) for the host-level HAProxy stack.
- Add `.env.e2e.example` (separated Development and Staging sections) and update `.gitignore` for `.env*`.
- Update `ForwardedHeadersOptions` in `GitcgNetCord.MainApp` so `X-Forwarded-For` and `X-Forwarded-Proto` from Docker bridge reverse proxies (`haproxy`) are accepted instead of dropped by default loopback-only proxy trust.
- Add explicit `Discord:AllowHeadlessInDevelopment` opt-in guard (`IsDevelopment()` only; fail-fast preserved in `Staging`, `Production`, and default `Development`) so `MainApp` and `InternalApi` Web/DB/API E2E runs without a Discord bot token when opted in.
- Implement `HoyolabMockOptions` and `MockHoyolabDelegatingHandler` (strict `!IsProduction()` guard) across `MainApp`, `MatchTracker`, and `InternalApi`, intercepting mock-token cookies while passing real `/hoyolab add` tokens through untouched.
- Implement `DevStatsSeeder` and `--seed` CLI entrypoint in `GitcgNetCord.MainApp` (strict `!IsProduction()` guard) to idempotently populate `DiscordUsers`, mock `HoyolabAccounts`, `ActiveHoyolabAccounts`, `GameVersions`, ~14 days of `CardSnapshots`, and ~30 `TrackedMatches`.
- Remove hardcoded `AppBuilderOptions:UseRemotePostgres` / `UseRemoteRedis` and static localhost connection strings from `src/AppHost/appsettings.Development.json` so Aspire `AppHost` defaults cleanly to standard Aspire orchestration when used for local debugging.

## Capabilities

### New Capabilities
- `e2e-staging-runtime`: Reproducible Docker Compose stack (`postgres`, `redis`, `db-migrate` EF bundle, `db-seed`, `main`, `match-tracker`, `internal-api`), external `proxy_net` reverse-proxy network wiring (`gitcg-main`), reverse proxy header trust in `MainApp`, OpenBao staging secret routing (`secret/gitcg-netcord/staging`), and Aspire `AppHost` development config cleanup.
- `hoyolab-mock-mode`: Non-production `HoyolabMock` configuration and `MockHoyolabDelegatingHandler` intercepting mock HoYoLAB requests in `MainApp`, `MatchTracker`, and `InternalApi` while preserving real HoYoLAB traffic.
- `dev-stats-seeder`: Non-production idempotent CLI seeder (`MainApp --seed`) populating baseline HoYoLAB accounts, `GameVersions`, `CardSnapshots`, and `TrackedMatches` for immediate UI, chart, and worker verification.

### Modified Capabilities
- `bot-readiness-monitoring`: Allow `Discord:AllowHeadlessInDevelopment=true` to bypass Discord token validation and Gateway startup exclusively when `IHostEnvironment.IsDevelopment()` is true, while preserving fail-fast token validation and readiness behavior in `Staging`, `Production`, and default `Development`.

## Impact

- **Infrastructure & Deployment**: Adds `docker-compose.e2e.yml`, `.env.e2e.example`, and updates `.gitignore`; delegates TLS termination and reverse-proxy routing to the shared host-level HAProxy stack over external Docker network `proxy_net`. No changes to production `Program.cs` migration policy (migrations run via dedicated `db-migrate` EF bundle container).
- **Aspire AppHost**: Cleans `src/AppHost/appsettings.Development.json` (no new Aspire resources added; `AppHost` remains scoped to local dev/debug while Staging runs on WSL2 Docker Compose).
- **Core / HoyolabHttpClient / MainApp / MatchTracker / InternalApi**: Adds headless dev guard in `GitcgNetCord.Core`/`MainApp`/`InternalApi`, `HoyolabMockOptions` + `MockHoyolabDelegatingHandler` in `HoyolabHttpClient`/`Core`/`MainApp`/`MatchTracker`/`InternalApi`, `DevStatsSeeder` + `--seed` entrypoint in `MainApp`, and `ForwardedHeadersOptions` proxy trust in `MainApp`.
- **Tests**: Unit tests in `tests/GitcgNetCord.MainApp.Tests` covering headless development guard, `MockHoyolabDelegatingHandler`, and `DevStatsSeeder` idempotency and production guards.
