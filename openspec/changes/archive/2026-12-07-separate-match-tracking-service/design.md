# Design

## Context

`MatchTrackingWorker`, `DailySnapshotWorker`, and `VersionSnapshotWorker` currently run inside `GitcgNetCord.MainApp` ([Program.cs](file:///C:/Users/pk9r/source/repos/pk9r/gitcg-netcord/src/GitcgNetCord.MainApp/Program.cs)), sharing the same process and container image as Discord Gateway command handling, SkiaSharp image rendering, Semantic Kernel/OpenAI, and Razor/Minimal API endpoints. See [proposal.md](file:///C:/Users/pk9r/source/repos/pk9r/gitcg-netcord/openspec/changes/separate-match-tracking-service/proposal.md) for motivation.

Inspection of the current implementation shows that match tracking polling and delivery only require PostgreSQL (`AppDbContext`), Redis (`HybridCache`), HoYoLAB HTTP services, OpenBao configuration, and Discord REST calls (`SendMessageAsync`, `GetApplicationEmojisAsync`). The only coupling to `MainApp`-specific components is `GatewayClient` injected into `DiscordMatchNotificationSender` / `ApplicationEmojiCacheService`, and a static call to `DailySnapshotProcessor.GetServerUtcOffset` inside `MatchNotificationDeliveryService`.

## Goals / Non-Goals

**Goals:**
- Isolate `MatchTrackingWorker` into a dedicated `GitcgNetCord.MatchTracker` executable wired into Aspire `AppHost` and `ServiceDefaults`.
- Share persistence (`AppDbContext`, entities, tracking repositories), HoYoLAB integration, and OpenBao bootstrapping via a new class library (`src/GitcgNetCord.Core`) without duplicating schema definitions.
- Deliver Discord notifications directly via Discord REST (`RestClient`) without establishing a Discord Gateway WebSocket connection or depending on `MainApp` availability.
- Keep EF Core migrations strictly CLI-driven (`dotnet ef`) with zero runtime migrations at startup.
- Package and release `GitcgNetCord.MatchTracker` via its own `Dockerfile` and `tracker-v*` release workflow so `release-v*` bot updates never rebuild or restart the tracker container.

**Non-Goals:**
- Moving `DailySnapshotWorker`, `VersionSnapshotWorker`, or `/api/reports/daily/trigger` out of `MainApp`.
- Changing `/tcg-track` slash commands, `ttrk-toggle` button behavior, match window detection rules, or database table schemas.
- Introducing an external message broker (e.g., RabbitMQ/Kafka) between `MainApp` and `MatchTracker`.

## Decisions

### 1. Shared Class Library (`GitcgNetCord.Core`) & Migration Ownership
Extract `AppDbContext`, entities, shared repositories (`HoyolabAccountService`, `ActiveHoyolabAccountService`, `TrackedMatchService`, `MatchTrackingDestinationService`, `DiscordDailyReportService`, `DiscordUserService`, etc.), HoYoLAB services, `MatchWindowDetector`, `MatchTypeWhitelistFilter`, `MatchTrackingProcessor`, `MatchNotificationDeliveryService`, `ApplicationEmojiCacheService`, `MatchTrackingOptions`, `OpenBaoConfigurationExtensions`, and `StartupValidationExtensions` into `src/GitcgNetCord.Core`. Move `GetServerUtcOffset` from `DailySnapshotProcessor` into `src/SharedUtils` so `MatchNotificationDeliveryService` has no dependency on snapshot processing.

Keep `Migrations/` and `AppDbContextFactory` in `src/GitcgNetCord.MainApp`, configuring `MigrationsAssembly("GitcgNetCord.MainApp")` on `MainApp`'s `UseNpgsql` registration so existing `dotnet ef ... --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` commands continue working unchanged. `GitcgNetCord.MatchTracker` never configures runtime migrations (`Database.Migrate()` / `EnsureCreated()` are strictly forbidden).

*Alternatives considered*:
- Duplicating `AppDbContext` and entity classes inside `MatchTracker` -> rejected due to schema drift risk between services.
- Moving `Migrations/` into `GitcgNetCord.Core` -> deferred/rejected to preserve the existing `dotnet ef` project/startup-project workflow paths in `MainApp`.

### 2. Gateway-Free Discord REST Delivery (`AddDiscordRest` / `RestClient`)
Refactor `DiscordMatchNotificationSender` and `ApplicationEmojiCacheService` to depend on `NetCord.Rest.RestClient` and a lightweight bot application ID resolver (derived from `Discord:Token` / `BotToken` or `GetCurrentUserAsync()` fallback) instead of `GatewayClient`.
- In `GitcgNetCord.MatchTracker`, register `builder.Services.AddDiscordRest(token)` (via `NetCord.Hosting.Services` / `NetCord.Hosting.Rest`) so no Gateway WebSocket is opened.
- In `GitcgNetCord.MainApp`, `AddDiscordGateway()` already registers/exposes `RestClient` (or `GatewayClient.Rest`), allowing `MainApp` to keep sharing `ApplicationEmojiCacheService` for `/update-emojis`, `DailyReportDeliveryService`, and `/tcg-track` commands.

*Alternatives considered*:
- Routing notifications over an internal HTTP endpoint on `MainApp` -> rejected because it reintroduces downtime coupling whenever `MainApp` restarts.

### 3. Shared Redis + Bounded L1 `HybridCache` Expiration
Both `MainApp` and `MatchTracker` connect to the same Redis resource (`AddRedisDistributedCache("redis")` + `AddHybridCache()`). Because `HybridCache` caches entries in each process's local L1 memory as well as Redis L2, `MainApp` invalidating `discord:application_emojis` or `card-roles:{lang}` during `/update-emojis` does not immediately evict `MatchTracker`'s L1 memory. Configure `HybridCacheEntryOptions.LocalCacheExpiration` to a short window (e.g., 5 minutes) alongside the 1-hour Redis `Expiration` in `ApplicationEmojiCacheService` and `HoyolabCardRoleService`.

### 4. Minimal `Sdk.Web` Host, `ServiceDefaults`, Shared Dev User Secrets, and Aspire `AppHost`
Build `src/GitcgNetCord.MatchTracker` with `Microsoft.NET.Sdk.Web` (without Razor/Blazor, OpenAPI/Scalar, SkiaSharp, OpenAI, or Discord Gateway/command modules) so it can invoke `builder.AddServiceDefaults()` and `app.MapDefaultEndpoints()`.
- `AddNpgsqlDbContext<AppDbContext>("gitcgnetcorddb")` and `AddRedisDistributedCache("redis")` automatically attach PostgreSQL and Redis readiness checks to `/health`, while `/alive` uses the `live` tag.
- No bot routes or `/api/reports/daily/trigger` endpoints are mapped on `MatchTracker`.
- Both `src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj` and `src/GitcgNetCord.MatchTracker/GitcgNetCord.MatchTracker.csproj` share a single readable `<UserSecretsId>gitcg-netcord</UserSecretsId>` (replacing the previous per-project GUIDs) so local `Development` runs via `aspire run` resolve `Discord:Token` and OpenBao settings from one shared local user-secrets store without duplicating secrets. `Production` never loads user secrets and continues using OpenBao / environment variables per container.
- `src/AppHost/AppHost.cs` adds `match-tracker` via `.AddDotnetProject("match-tracker", "../GitcgNetCord.MatchTracker/GitcgNetCord.MatchTracker.csproj").WithHttpHealthCheck("/health")` wired to the same `redis` and `gitcgnetcorddb` resources (honoring `AppBuilderOptions:UseRemoteRedis` and `UseRemotePostgres`).

*Alternatives considered*:
- `Microsoft.NET.Sdk.Worker` without Kestrel -> rejected because Aspire's `.WithHttpHealthCheck("/health")`, `ServiceDefaults.MapDefaultEndpoints()`, and the container `HEALTHCHECK` rely on `/health` and `/alive` HTTP endpoints.
- Keeping separate `UserSecretsId` values per executable project -> rejected because `MatchTracker` fails startup validation under `aspire run` unless developers duplicate `Discord:Token` and OpenBao credentials across both projects.

### 5. Independent Container & CI/CD Release Cadence
- Add `src/GitcgNetCord.MatchTracker/Dockerfile` (multi-stage `.NET 11` Alpine build copying only `GitcgNetCord.MatchTracker`, `GitcgNetCord.Core`, `HoyolabHttpClient`, `ServiceDefaults`, `SharedUtils`, plus `HEALTHCHECK` against `http://127.0.0.1:8080/health`). Note that `MatchTracker` excludes `GitcgSkia` and Skia native dependencies, keeping the image smaller.
- Add `.github/workflows/tracker-release.yml` triggered on `tracker-v*` tags (and `workflow_dispatch`) that calls `ci.yml` verification, builds `src/GitcgNetCord.MatchTracker/Dockerfile`, pushes `ghcr.io/<repo>-tracker:<tag>` (and `latest` for stable tags), and publishes a GitHub Release.
- `.github/workflows/docker-release.yml` continues triggering on `release-v*` for `src/GitcgNetCord.MainApp/Dockerfile` only.

## Risks / Trade-offs

- **[Brief duplicate poll during initial cutover]** -> When transitioning from the monolith to the split deployment, running old `MainApp` (with `MatchTrackingWorker`) and new `MatchTracker` simultaneously for a polling tick could poll the same account twice. *Mitigation*: Deploy updated `MainApp` (without `MatchTrackingWorker`) before or right alongside starting `MatchTracker`, or stop the old `MainApp` container before starting both new containers.
- **[Shared database schema evolution across independently released containers]** -> If a future `MainApp` migration alters columns used by `MatchTracker`, an older `MatchTracker` container could fail EF queries. *Mitigation*: Keep schema migrations additive/backward-compatible via `dotnet ef`, and only cut a `tracker-v*` release when `GitcgNetCord.MatchTracker` or shared tracking models actually change.
- **[Shared `Discord:Token` across two services]** -> Both containers require `Discord:Token` via OpenBao/environment. *Mitigation*: `MatchTracker` only uses `RestClient` (never opens a Gateway WebSocket), so Discord does not treat it as a competing bot session; OpenBao secret path/policy can still be scoped or rotated centrally.
- **[L1 cache lag after `/update-emojis`]** -> `MatchTracker` may render `:question:` or old emojis for newly added characters for up to `LocalCacheExpiration` (5 minutes). *Mitigation*: 5-minute `LocalCacheExpiration` bounds staleness without adding Redis pub/sub complexity.
- **[Local user-secrets ID migration]** -> Renaming `<UserSecretsId>` on `GitcgNetCord.MainApp` to the shared `gitcg-netcord` ID moves the local secrets directory away from the old `84407954-6c48-4030-ba22-b3e8b16583d1` GUID. *Mitigation*: Migrate existing local `secrets.json` entries to the `gitcg-netcord` user-secrets store (or re-run `dotnet user-secrets set` targeting `src/GitcgNetCord.MainApp`) when applying this change so both `main` and `match-tracker` start under `aspire run`.

## Migration Plan

1. Refactor shared entities, `AppDbContext`, repositories, HoYoLAB services, OpenBao configuration, and match-tracking services into `src/GitcgNetCord.Core` and `src/SharedUtils` (zero DB schema changes, so no EF Core migration is required).
2. Add `src/GitcgNetCord.MatchTracker`, wire it into `GitcgNetCord.slnx`, `src/AppHost/AppHost.cs`, and `tests/GitcgNetCord.MainApp.Tests`.
3. Verify locally via Aspire `AppHost` and `dotnet test`, then build and publish the initial `tracker-v*` container image alongside `release-v*` for `MainApp`.
4. **Cutover & Rollback**: Roll out updated `MainApp` (`MatchTrackingWorker` removed) and start `MatchTracker` against the existing PostgreSQL + Redis instances. Rollback is reverting `MainApp` to the prior `release-v*` image and stopping the `MatchTracker` container.
