# Proposal

## Why

`POST /api/reports/daily/trigger` (`DailyReportEndpoints`) and local OpenAPI/Scalar endpoints are currently hosted directly inside `GitcgNetCord.MainApp` alongside the Discord Gateway bot and the public-facing Blazor Web Auth UI (`/auth/hoyolab`). Keeping internal operational HTTP endpoints on the same web host increases the attack surface when `MainApp` is prepared for reverse-proxy exposure and tightly couples internal API execution to the Discord bot container lifecycle.

## What Changes

- Extract shared card snapshot, card statistics calculation, daily snapshot processing, and Discord REST daily report delivery types (`CardSnapshotService`, `ICardStatsCalculator`/`CardStatsCalculator`, `DailyReportDeliveryService`, `DailySnapshotProcessor`, `DailyReportModels`, `PeriodicStatsResult`) from `GitcgNetCord.MainApp` into `src/GitcgNetCord.Core`, refactoring `DailyReportDeliveryService` to depend on `NetCord.Rest.RestClient` instead of `GatewayClient`.
- Create a standalone minimal ASP.NET Core service (`src/GitcgNetCord.InternalApi`) that hosts `DailyReportEndpoints` (`POST /api/reports/daily/trigger`), registers OpenAPI + Scalar (`/scalar/v1`) in `Development`, exposes `/health` and `/alive` via `ServiceDefaults`, loads optional OpenBao secrets, and delivers Discord reports via `AddDiscordRest` without opening a Discord Gateway session.
- Remove `DailyReportEndpoints` and OpenAPI/Scalar registration from `GitcgNetCord.MainApp`, leaving `DailySnapshotWorker` and `VersionSnapshotWorker` running in `MainApp`.
- Register the new `internal-api` project resource in `src/AppHost/AppHost.cs` referencing existing `redis` and `gitcgnetcorddb` resources with `.WithHttpHealthCheck("/health")` and shared `<UserSecretsId>gitcg-netcord</UserSecretsId>`.
- Add `src/GitcgNetCord.InternalApi/Dockerfile` and `.github/workflows/internal-api-release.yml` (`internal-api-v*` tags -> `ghcr.io/<repo>-internal-api`) so internal API builds and releases stay independent of `MainApp` (`release-v*`) and `MatchTracker` (`tracker-v*`).

## Capabilities

### New Capabilities
- `internal-api-service`: Standalone internal HTTP API runtime that hosts administrative/operational endpoints such as `POST /api/reports/daily/trigger` (and `Development`-only OpenAPI/Scalar docs) outside `MainApp`, delivers Discord notifications via `RestClient` without Gateway connectivity, exposes `/health` and `/alive`, and builds/releases independently via `internal-api-v*` tags without publishing ports publicly.

### Modified Capabilities
- `card-daily-thread-report`: Move the HTTP hosting boundary for `POST /api/reports/daily/trigger` and `Development`-only OpenAPI/Scalar documentation (`/scalar/v1`) from `GitcgNetCord.MainApp` to `GitcgNetCord.InternalApi` while preserving endpoint behavior and automatic `DailySnapshotWorker` execution in `MainApp`.

## Impact

- **Infrastructure & Aspire AppHost**: No new database schemas, EF Core migrations, or backing cache/database instances are introduced. `src/AppHost/AppHost.cs` wires `internal-api` to existing `redis` and `gitcgnetcorddb` resources with `/health`. Production deployment isolates `GitcgNetCord.InternalApi` on private/internal networks with unpublished host ports (`8080`/`8081`).
- **Projects & Solution (`GitcgNetCord.slnx`)**:
  - `src/GitcgNetCord.Core` gains shared daily report/snapshot services (`AddDailyReportCoreServices()`).
  - New executable project `src/GitcgNetCord.InternalApi` (`Program.cs`, `Endpoints/DailyReportEndpoints.cs`, `Dockerfile`, `appsettings*.json`).
  - `src/GitcgNetCord.MainApp` removes `MapDailyReportEndpoints()`, OpenAPI/Scalar registration, and local duplicates of extracted Core types while retaining `DailySnapshotWorker` and `VersionSnapshotWorker`.
  - `tests/GitcgNetCord.MainApp.Tests` updates namespaces and adds host/REST delivery/endpoint coverage for `InternalApiHost` and `MainApp`.
- **CI/CD & Container Releases**:
  - `.github/workflows/ci.yml` continues verifying the full solution (`GitcgNetCord.slnx`).
  - New `.github/workflows/internal-api-release.yml` builds and publishes `ghcr.io/<repo>-internal-api` on `internal-api-v*` tags.
