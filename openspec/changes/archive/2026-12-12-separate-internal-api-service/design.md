# Design

## Context

`GitcgNetCord.MatchTracker` was previously extracted from `GitcgNetCord.MainApp` into `src/GitcgNetCord.MatchTracker` backed by shared `src/GitcgNetCord.Core`. However, `POST /api/reports/daily/trigger` (`DailyReportEndpoints`) and `Development` OpenAPI/Scalar endpoints remain inside `GitcgNetCord.MainApp`. Because `MainApp` also serves Blazor Interactive Server (`/auth/hoyolab`) for public reverse-proxy access, keeping unauthenticated operational trigger endpoints inside `MainApp` increases public exposure risk and couples internal API deployment to the Discord Gateway bot.

## Goals / Non-Goals

**Goals:**
- Separate `POST /api/reports/daily/trigger` and `Development` OpenAPI/Scalar documentation into a dedicated `GitcgNetCord.InternalApi` host (`src/GitcgNetCord.InternalApi`).
- Share `CardSnapshotService`, `ICardStatsCalculator`/`CardStatsCalculator`, `DailyReportDeliveryService`, `DailySnapshotProcessor`, and daily report/stats models via `GitcgNetCord.Core` (`AddDailyReportCoreServices()`) so `MainApp` and `InternalApi` run identical business logic without duplication.
- Deliver Discord daily reports from `InternalApi` using `NetCord.Rest.RestClient` (`AddDiscordRest`) and `ApplicationEmojiCacheService`, without establishing a Gateway WebSocket session.
- Keep `InternalApi` free of built-in HTTP auth (isolated at the network/compose layer by leaving ports unpublished / internal-only, matching `MatchTracker`), while failing fast at startup on invalid OpenBao or missing `Discord:Token`.
- Wire `internal-api` into `src/AppHost/AppHost.cs` and `GitcgNetCord.slnx`, and add its `Dockerfile` and `internal-api-v*` release workflow.

**Non-Goals:**
- Moving `DailySnapshotWorker` or `VersionSnapshotWorker` out of `GitcgNetCord.MainApp`.
- Implementing built-in API key/token middleware on `InternalApi` or changing the `/api/reports/daily/trigger` request/response schema.
- Fixing unrelated `MainApp` web issues (`_framework/blazor.web.js`, `ForwardedHeaders` trusted proxy configuration, `Home.razor` `/` / sample `GET /api/`, or HAProxy deployment), which are tracked in separate GitHub issues.
- Altering database schemas or adding EF Core migrations (`MainApp` retains `Migrations/` ownership; startup never executes runtime migrations).

## Decisions

### 1. Shared Daily Snapshot & Report Delivery Core (`GitcgNetCord.Core`)
Move `DailyReportModels.cs`, `PeriodicStatsResult.cs`, `CardSnapshotService.cs`, `CardStatsCalculator.cs`, `DailyReportDeliveryService.cs`, and `DailySnapshotProcessor.cs` into `src/GitcgNetCord.Core`, and expose `CoreServiceCollectionExtensions.AddDailyReportCoreServices()` alongside `AddHoyolabCoreServices()` and `AddMatchTrackingCoreServices()`.
- Refactor `DailyReportDeliveryService` to inject `NetCord.Rest.RestClient` instead of `GatewayClient` (following the exact pattern already used by `DiscordMatchNotificationSender` and `ApplicationEmojiCacheService` in `Core`).
- Add `<InternalsVisibleTo Include="GitcgNetCord.InternalApi" />` to `src/GitcgNetCord.Core/GitcgNetCord.Core.csproj`.
- Keep EF Core `Migrations/` and `AppDbContextFactory` exclusively in `src/GitcgNetCord.MainApp`.

*Alternatives considered*:
- Duplicating `DailySnapshotProcessor` / `DailyReportDeliveryService` inside `GitcgNetCord.InternalApi` -> rejected because `DailySnapshotWorker` remains in `MainApp` and logic drift between scheduled and manual daily reports would follow.
- Moving `DailySnapshotWorker` and `VersionSnapshotWorker` into `InternalApi` as well -> rejected to keep PR scope focused strictly on isolating HTTP internal APIs from `MainApp`.

### 2. Standalone `GitcgNetCord.InternalApi` Host (`InternalApiHost.Build`)
Create `src/GitcgNetCord.InternalApi` (`Microsoft.NET.Sdk.Web`, `<UserSecretsId>gitcg-netcord</UserSecretsId>`, referencing `GitcgNetCord.Core`, `HoyolabHttpClient`, `ServiceDefaults`, `SharedUtils`, plus `Microsoft.AspNetCore.OpenApi` and `Scalar.AspNetCore`):
- Exposes `public static class InternalApiHost.Build(string[] args, Action<WebApplicationBuilder>? configureBuilder = null, bool useExternalBackingServices = true)` for clean testability (matching `MatchTrackerHost.Build`).
- Calls `builder.AddServiceDefaults()`, `builder.Configuration.AddOpenBaoConfiguration()`, `configureBuilder?.Invoke(builder)`, `builder.Configuration.ValidateDiscordConfiguration()`.
- When `useExternalBackingServices` is `true`, wires `AddRedisDistributedCache("redis")`, `AddHybridCache()`, and `AddNpgsqlDbContext<AppDbContext>("gitcgnetcorddb")` (without `MigrationsAssembly` or runtime migrations).
- Registers `AddDiscordRest(...)`, `AddHoyolabCoreServices()`, `AddDailyReportCoreServices()`, and `AddOpenApi()`.
- Maps `app.MapOpenApi()` and `app.MapScalarApiReference(...)` only when `app.Environment.IsDevelopment()`.
- Maps `app.MapDailyReportEndpoints()` (`POST /api/reports/daily/trigger`) and `app.MapDefaultEndpoints()` (`/health`, `/alive`).
- Runs no Discord Gateway client, no Blazor/Razor components, no SkiaSharp, and no background snapshot workers.

### 3. `GitcgNetCord.MainApp` & `AppHost` Updates
- Remove `Endpoints/DailyReportEndpoints.cs`, `MapDailyReportEndpoints()`, `AddOpenApi()`, `MapOpenApi()`, and `MapScalarApiReference(...)` from `GitcgNetCord.MainApp`.
- `MainApp` continues calling `AddDailyReportCoreServices()` (via `AddAppServices()`) for `DailySnapshotWorker`, `VersionSnapshotWorker`, slash commands, and dashboard interactions.
- Remove unused `Microsoft.AspNetCore.OpenApi` and `Scalar.AspNetCore` package references from `GitcgNetCord.MainApp.csproj` (keeping `Directory.Packages.props` centralized versions for `InternalApi`).
- Add `internal-api` (`../GitcgNetCord.InternalApi/GitcgNetCord.InternalApi.csproj`) in `src/AppHost/AppHost.cs` with `.WithHttpHealthCheck("/health")` and `redis` / `gitcgnetcorddb` references matching `main` and `match-tracker`.

### 4. Container Packaging & Independent Release Workflow
- Add `src/GitcgNetCord.InternalApi/Dockerfile` using multi-stage `.NET 11` Alpine build copying only required projects (`Core`, `HoyolabHttpClient`, `ServiceDefaults`, `SharedUtils`, `InternalApi`) with `HEALTHCHECK` probing `http://127.0.0.1:8080/health`.
- Add `.github/workflows/internal-api-release.yml` triggered on `internal-api-v*` tags (plus `workflow_dispatch`), calling `.github/workflows/ci.yml` and pushing `ghcr.io/<repo>-internal-api:<tag>` (plus `latest` for non-prerelease tags).
- Update `docs/wiki/Self-Hosting-and-Deployment.md` to reflect that `POST /api/reports/daily/trigger` now lives in `GitcgNetCord.InternalApi` rather than `MainApp`.

## Risks / Trade-offs

- **[Unauthenticated trigger endpoint on internal container]** -> `InternalApi` relies on network isolation (unpublished host ports, not attached to public reverse proxies) rather than in-app API keys. *Mitigation*: Clearly documented in specs and deployment guide; future auth middleware can be added solely in `GitcgNetCord.InternalApi`.
- **[L1 `HybridCache` staleness after `/update-emojis`]** -> `InternalApi` caches Discord application emojis in local L1 + Redis L2. *Mitigation*: `ApplicationEmojiCacheService` already configures 5-minute `LocalCacheExpiration` alongside 1-hour Redis `Expiration`.

## Migration Plan

1. Extract daily snapshot/report models, repositories, calculator, delivery service (`RestClient`), and processor into `src/GitcgNetCord.Core` and update namespaces/references across `MainApp` and `Tests`.
2. Add `src/GitcgNetCord.InternalApi`, wire into `GitcgNetCord.slnx` and `src/AppHost/AppHost.cs`, and remove `DailyReportEndpoints` + OpenAPI/Scalar from `MainApp`.
3. Run scoped `dotnet test` and full solution `Release` build & tests (`dotnet build` / `dotnet test GitcgNetCord.slnx`).
4. Add `Dockerfile` and `.github/workflows/internal-api-release.yml`, update deployment documentation, and open PR to `dev`.
