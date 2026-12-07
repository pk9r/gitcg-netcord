# Proposal: Update Aspire to 17.0.1 and Align EF Core 11

## Why

Aspire `17.0.1` has been released as a stable patch update across all hosting, Redis, and PostgreSQL integrations—importantly graduating `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` out of the `13.6.5` pin onto stable `17.0.1` with `Npgsql.EntityFrameworkCore.PostgreSQL` `11.0.0` (EF Core 11). Upgrading the full Aspire stack, ServiceDefaults observability/resilience dependencies, and EF Core 11 packages aligns the entire solution with `.NET 11` and the installed `dotnet-ef` `11.0.0` CLI while removing the explicit PostgreSQL `17.6` container tag pin in local AppHost orchestration.

## What Changes

- **Aspire Hosting & Client Packages (`17.0.1`)**:
  - Upgrade `Aspire.Hosting.AppHost`, `Aspire.Hosting.Dotnet`, `Aspire.Hosting.PostgreSQL`, `Aspire.Hosting.Redis`, and `Aspire.StackExchange.Redis.DistributedCaching` from `17.0.0` to `17.0.1` in `Directory.Packages.props`.
  - **BREAKING**: Upgrade `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` from `13.6.5` to `17.0.1`, unlocking `Npgsql.EntityFrameworkCore.PostgreSQL` `11.0.0` (`Npgsql` 11 / EF Core 11) on `net11.0`.
- **EF Core 11 Alignment**:
  - Upgrade `Microsoft.EntityFrameworkCore.Design` and `Microsoft.EntityFrameworkCore.InMemory` from `10.0.14` to `11.0.0` in `Directory.Packages.props`.
- **ServiceDefaults Dependencies**:
  - Upgrade `Microsoft.Extensions.Http.Resilience` and `Microsoft.Extensions.ServiceDiscovery` from `11.0.0` to `11.0.1`.
  - Upgrade `OpenTelemetry.Exporter.OpenTelemetryProtocol`, `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Instrumentation.AspNetCore`, `OpenTelemetry.Instrumentation.Http`, and `OpenTelemetry.Instrumentation.Runtime` from `1.20.x` to `1.21.0`.
- **AppHost Local PostgreSQL Container**:
  - **BREAKING**: Remove `.WithImageTag("17.6")` from `builder.AddPostgres(...)` in `src/AppHost/AppHost.cs` so local Aspire orchestration uses the Aspire 17 default PostgreSQL container image (`18.3` with `/var/lib/postgresql` volume layout).
- **Developer Tooling & Documentation**:
  - Upgrade the global `Aspire.Cli` tool from `17.0.0` to `17.0.1`.
  - Retain the repository's `.agents/skills/aspire*` skill files without deleting static copies.
  - Update `openspec/config.yaml`, `docs/aci-setup.md`, and `README.md` to reflect Aspire `17.0.1`, EF Core `11.0`, and default Aspire PostgreSQL container usage.

## Capabilities

### New Capabilities
None.

### Modified Capabilities
None. (Infrastructure, package alignment, and local orchestration upgrade with no changes to Discord bot capabilities or domain behavior; `skip_specs: true` is set in `.openspec.yaml`.)

## Impact

- **Infrastructure Requirements**: No new databases, caches, or Aspire AppHost resources are added. Existing `postgresql`, `gitcgnetcorddb`, `redis`, `main`, and `match-tracker` resources remain in place, with the local `postgresql` container switching from pinned `17.6` to Aspire 17's default `18.3` image (local dev volumes initialized under `17.6` will require recreation or manual migration if not using `AppBuilderOptions:UseRemotePostgres`).
- **Affected Files**:
  - `Directory.Packages.props`
  - `src/AppHost/AppHost.cs`
  - `openspec/config.yaml`
  - `docs/aci-setup.md`, `README.md`
- **Verification**: Requires checking EF Core 11 model/snapshot compatibility (`dotnet ef migrations has-pending-model-changes`), full solution build, and running xUnit test suites.
