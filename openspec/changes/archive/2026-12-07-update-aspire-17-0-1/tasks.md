# Tasks

## 1. Central Package Management & Tooling Upgrade

- [x] 1.1 Check `aspire ps` and stop active application resources (`aspire resource main stop`, and `match-tracker` if running) to prevent Windows file-lock errors, then verify no locks remain before package updates.
- [x] 1.2 Update `Directory.Packages.props`: bump `Aspire.Hosting.AppHost`, `Aspire.Hosting.Dotnet`, `Aspire.Hosting.PostgreSQL`, `Aspire.Hosting.Redis`, `Aspire.StackExchange.Redis.DistributedCaching`, and `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` to `17.0.1`; bump `Microsoft.EntityFrameworkCore.Design` and `Microsoft.EntityFrameworkCore.InMemory` to `11.0.0`; bump `Microsoft.Extensions.Http.Resilience` and `Microsoft.Extensions.ServiceDiscovery` to `11.0.1`; bump `OpenTelemetry.*` packages (`Exporter.OpenTelemetryProtocol`, `Extensions.Hosting`, `Instrumentation.AspNetCore`, `Instrumentation.Http`, `Instrumentation.Runtime`) to `1.21.0`; verify `dotnet restore GitcgNetCord.slnx` succeeds with zero package downgrade or conflict errors.
- [x] 1.3 Upgrade global `Aspire.Cli` to `17.0.1` (`dotnet tool update -g Aspire.Cli`) and verify `aspire --version` reports `17.0.1+...` while keeping `.agents/skills/aspire*` intact.

## 2. EF Core 11 Verification & Aspire AppHost Wiring

- [x] 2.1 Verify EF Core 11 model compatibility against existing migrations by running `dotnet ef migrations has-pending-model-changes --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` (if pending changes are reported, generate and apply an additive migration via `dotnet ef migrations add` and `dotnet ef database update` with `--project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`; never add runtime migration calls to `Program.cs`).
- [x] 2.2 Remove `.WithImageTag("17.6")` from `builder.AddPostgres(...)` in `src/AppHost/AppHost.cs` so local Aspire orchestration uses Aspire 17's default PostgreSQL container image (`18.3`), and verify `src/AppHost/AppHost.csproj` compiles cleanly with `dotnet build src/AppHost/AppHost.csproj --no-restore`.

## 3. Documentation & Configuration Alignment

- [x] 3.1 Update `openspec/config.yaml` (`Stack` line for `.NET Aspire 17.0.1` and `EF Core 11.0 (PostgreSQL)` without the `pinned for Aspire Npgsql` note), `docs/aci-setup.md` (Aspire CLI `17.0.1`, `EF Core 11`, and default Aspire PostgreSQL container note), and `README.md` (Aspire `17.0.1` and local PostgreSQL container volume note); verify references match the updated package versions.

## 4. Build & Test Verification

- [x] 4.1 Run solution-wide Release build (`dotnet build GitcgNetCord.slnx --configuration Release --no-restore`) and confirm zero errors or Aspire deprecation warnings.
- [x] 4.2 Run all xUnit test projects (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj --configuration Release --no-build` and `dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj --configuration Release --no-build` via `run-tests`) and verify 100% pass rate.
- [x] 4.3 If Aspire resources were stopped in task 1.1, restart them (`aspire resource main start`) and verify health via `aspire ps`.
