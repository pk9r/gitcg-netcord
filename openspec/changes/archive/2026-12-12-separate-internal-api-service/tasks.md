# Tasks

## 1. Shared Daily Snapshot & Report Services (`GitcgNetCord.Core`)

- [x] 1.1 Move `DailyReportModels.cs`, `PeriodicStatsResult.cs`, `CardSnapshotService.cs`, `CardStatsCalculator.cs`, `DailyReportDeliveryService.cs`, and `DailySnapshotProcessor.cs` from `src/GitcgNetCord.MainApp` into `src/GitcgNetCord.Core`, refactoring `DailyReportDeliveryService` to inject `NetCord.Rest.RestClient` instead of `GatewayClient`.
- [x] 1.2 Add `AddDailyReportCoreServices()` to `CoreServiceCollectionExtensions` in `src/GitcgNetCord.Core` and add `<InternalsVisibleTo Include="GitcgNetCord.InternalApi" />` to `src/GitcgNetCord.Core/GitcgNetCord.Core.csproj`; update `src/GitcgNetCord.MainApp` callers (`Extensions.cs`, workers, commands, autocompletes, interactions) to consume the `GitcgNetCord.Core` namespaces.

## 2. Aspire AppHost & `GitcgNetCord.InternalApi` Service

- [x] 2.1 Create `src/GitcgNetCord.InternalApi/GitcgNetCord.InternalApi.csproj` (`Microsoft.NET.Sdk.Web`, `<UserSecretsId>gitcg-netcord</UserSecretsId>`, referencing `GitcgNetCord.Core`, `HoyolabHttpClient`, `ServiceDefaults`, `SharedUtils`, `Microsoft.AspNetCore.OpenApi`, and `Scalar.AspNetCore`) and add it to `GitcgNetCord.slnx`.
- [x] 2.2 Move `DailyReportEndpoints.cs` into `src/GitcgNetCord.InternalApi/Endpoints/DailyReportEndpoints.cs` and implement `src/GitcgNetCord.InternalApi/Program.cs` (`InternalApiHost.Build`), `appsettings.json`, `appsettings.Development.json`, and `Properties/launchSettings.json` wiring `ServiceDefaults`, OpenBao validation, Redis + PostgreSQL (without runtime migrations), `AddDiscordRest`, `AddHoyolabCoreServices`, `AddDailyReportCoreServices`, `Development`-only OpenAPI/Scalar, `MapDailyReportEndpoints()`, and `MapDefaultEndpoints()`.
- [x] 2.3 Register the `internal-api` project resource in `src/AppHost/AppHost.cs` wired to `redis` and `gitcgnetcorddb` with `.WithHttpHealthCheck("/health")` (respecting `UseRemoteRedis` and `UseRemotePostgres`).

## 3. `GitcgNetCord.MainApp` Decoupling & Tests

- [x] 3.1 Remove `DailyReportEndpoints.cs`, `app.MapDailyReportEndpoints()`, `AddOpenApi()`/`MapOpenApi()`/`MapScalarApiReference()`, and unused `Microsoft.AspNetCore.OpenApi` / `Scalar.AspNetCore` references from `src/GitcgNetCord.MainApp` while keeping `DailySnapshotWorker` and `VersionSnapshotWorker` registered and running cleanly.
- [x] 3.2 Update `tests/GitcgNetCord.MainApp.Tests` for moved `GitcgNetCord.Core` namespaces and add xUnit tests covering `InternalApiHost` startup validation, DI registration (`RestClient` without `GatewayClient` or `DailySnapshotWorker`), `/health` & `/alive`, `Development`-only `/scalar/v1`, `POST /api/reports/daily/trigger` execution & `RestClient` delivery, and confirming `MainApp` no longer exposes `POST /api/reports/daily/trigger`.
- [x] 3.3 Run scoped tests (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`) and confirm all tests pass.

## 4. Container Packaging, Workflow, Docs & Validation

- [x] 4.1 Add `src/GitcgNetCord.InternalApi/Dockerfile` (multi-stage `.NET 11` Alpine build with `/health` `HEALTHCHECK`) and `.github/workflows/internal-api-release.yml` (`internal-api-v*` tags pushing `ghcr.io/<repo>-internal-api`).
- [x] 4.2 Update `docs/wiki/Self-Hosting-and-Deployment.md` to document that `/api/reports/daily/trigger` is now hosted in `GitcgNetCord.InternalApi` (not `MainApp`), and run full solution verification (`dotnet restore GitcgNetCord.slnx`, `dotnet build GitcgNetCord.slnx --configuration Release --no-restore`, `dotnet test GitcgNetCord.slnx --configuration Release --no-build`) plus `openspec validate separate-internal-api-service`.
