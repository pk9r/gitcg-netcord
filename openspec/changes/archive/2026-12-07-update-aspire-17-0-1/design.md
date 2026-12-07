# Design: Update Aspire to 17.0.1 and Align EF Core 11

## Context

The solution uses Central Package Management (`Directory.Packages.props`) targeting `net11.0`. Currently:
- `AppHost` (`src/AppHost/AppHost.csproj`) and Redis client packages are on Aspire `17.0.0`, while `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` was held at `13.6.5` (with `Microsoft.EntityFrameworkCore.Design` and `Microsoft.EntityFrameworkCore.InMemory` at `10.0.14`) because `17.0.0` lacked a stable GA package at the time.
- `ServiceDefaults` (`src/ServiceDefaults/ServiceDefaults.csproj`) references `Microsoft.Extensions.Http.Resilience` and `Microsoft.Extensions.ServiceDiscovery` `11.0.0`, and `OpenTelemetry.*` `1.20.1`/`1.20.2`.
- `src/AppHost/AppHost.cs` pins `.WithImageTag("17.6")` on `builder.AddPostgres(...)`.
- The codebase does not use `Npgsql.DependencyInjection`, `Multiplexing=true`, `NpgsqlLargeObjectManager`, or `SqlVector<T>`. Application startup never runs runtime migrations; schema changes are strictly managed via `dotnet ef` (`11.0.0` installed).

See `proposal.md` for motivation and scope.

## Goals / Non-Goals

**Goals:**
- Align all Aspire hosting and client packages (`Aspire.Hosting.*`, `Aspire.StackExchange.Redis.DistributedCaching`, `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL`) to stable `17.0.1`.
- Align EF Core tooling and test provider packages (`Microsoft.EntityFrameworkCore.Design`, `Microsoft.EntityFrameworkCore.InMemory`) with `Npgsql.EntityFrameworkCore.PostgreSQL` `11.0.0`.
- Update `ServiceDefaults` resilience, service discovery, and OpenTelemetry packages to their latest compatible patch/minor releases (`11.0.1` and `1.21.0`).
- Remove the `17.6` PostgreSQL container tag pin in `AppHost.cs` so local Aspire defaults to Aspire 17's standard PostgreSQL image (`18.3`).
- Keep existing repository-local `.agents/skills/aspire*` skill files intact for Antigravity compatibility.

**Non-Goals:**
- Do not modify Discord bot commands, SkiaSharp rendering, or `AppDbContext` domain models unless EF Core 11 model validation uncovers an unexpected discrepancy.
- Do not introduce runtime database migrations (`Database.Migrate()` / `EnsureCreated()`) at startup.
- Do not run `aspire agent init --remove-skill-copies` (preserving `.agents/skills/aspire*`).
- Do not upgrade unrelated packages (`Scalar.AspNetCore`, `Microsoft.SemanticKernel`, `SkiaSharp`, `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio`).

## Decisions

### Decision 1: Full Package Alignment to Aspire `17.0.1` and EF Core `11.0.0`
- **Approach**: In `Directory.Packages.props`, update all `Aspire.*` packages (including `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` from `13.6.5` to `17.0.1`) and bump `Microsoft.EntityFrameworkCore.Design` and `Microsoft.EntityFrameworkCore.InMemory` from `10.0.14` to `11.0.0`.
- **Rationale**: `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` `17.0.1` now targets `net11.0` directly with `Npgsql.EntityFrameworkCore.PostgreSQL` `11.0.0`, removing the last `13.6.5` / EF Core `10.0.14` holdover and matching `dotnet-ef` `11.0.0`.
- **Alternatives Considered**: Patching only `17.0.0 -> 17.0.1` while keeping `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` at `13.6.5`. Rejected because stable `17.0.1` is now available and eliminates version skew.

### Decision 2: Include ServiceDefaults Observability and Resilience Updates
- **Approach**: Update `Microsoft.Extensions.Http.Resilience` and `Microsoft.Extensions.ServiceDiscovery` to `11.0.1`, and `OpenTelemetry.*` packages in `ServiceDefaults` to `1.21.0`.
- **Rationale**: Keeps `ServiceDefaults` aligned with `net11.0` patch fixes and current OpenTelemetry instrumentation (`>= 1.18.0` required by Aspire `17.0.1`).
- **Alternatives Considered**: Leaving `ServiceDefaults` packages unchanged. Rejected to avoid a separate follow-up maintenance bump for Aspire's core telemetry/resilience layer.

### Decision 3: Remove `.WithImageTag("17.6")` in `AppHost.cs`
- **Approach**: Remove `.WithImageTag("17.6")` from `builder.AddPostgres(name: "postgresql", password: postgresPassword)` in `src/AppHost/AppHost.cs`.
- **Rationale**: Lets Aspire `17.0.1` manage the default PostgreSQL container image (`18.3`) and automatic `/var/lib/postgresql` volume path without manual image pinning.
- **Alternatives Considered**: Retaining `.WithImageTag("17.6")`. Declined per developer direction to adopt Aspire's default PostgreSQL image.

### Decision 4: Preserve Static `.agents/skills/aspire*` Copies and Update Docs/Config
- **Approach**: Keep `.agents/skills/aspire*` in place despite `aspire doctor`'s static-copy warning, update global `Aspire.Cli` to `17.0.1`, and update `openspec/config.yaml`, `docs/aci-setup.md`, and `README.md` to document Aspire `17.0.1`, EF Core `11.0`, and default Aspire PostgreSQL container behavior.
- **Rationale**: Removing `.agents/skills/aspire*` via `aspire agent init --remove-skill-copies` would strip repo-local skills used by Antigravity workflows documented in `docs/aci-setup.md`.
- **Alternatives Considered**: Running `aspire agent init --remove-skill-copies`. Rejected to preserve Antigravity's repo-scoped skill set.

## Risks / Trade-offs

- **[Risk] Local PostgreSQL `17.6` Docker volume incompatibility when moving to default `18.3`** -> *Mitigation*: Aspire `17.0.1` mounts PostgreSQL 18+ volumes at `/var/lib/postgresql` rather than `/var/lib/postgresql/data`; document in `README.md` / `docs/aci-setup.md` that existing local `17.6` dev volumes must be recreated/re-seeded or replaced with `AppBuilderOptions:UseRemotePostgres` if preserving local data.
- **[Risk] EF Core 10 -> 11 model snapshot or query translation differences (`jsonb` `HasDefaultValueSql("'[]'::jsonb")`, `HasConversion`)** -> *Mitigation*: Run `dotnet ef migrations has-pending-model-changes --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` and execute all unit tests (`GitcgNetCord.MainApp.Tests` and `GitcgSkia.Tests`) after updating packages; if EF Core 11 reports pending model changes, generate an explicit migration via `dotnet ef migrations add` (never runtime migration).
- **[Risk] Aspire `17.0.1` / OpenTelemetry `1.21.0` transitive version resolution or file locks if AppHost is active** -> *Mitigation*: Check `aspire ps` and stop `main` / `match-tracker` if running before `dotnet restore` / `build` / `test`.

## Migration Plan

1. Verify `aspire ps` (stop `main` resource if active).
2. Update `Directory.Packages.props` (`Aspire.*` `17.0.1`, `EF Core` `11.0.0`, `ServiceDefaults` packages `11.0.1` / `1.21.0`).
3. Remove `.WithImageTag("17.6")` in `src/AppHost/AppHost.cs`.
4. Update global `Aspire.Cli` (`dotnet tool update -g Aspire.Cli` or `aspire update --self`).
5. Restore and build `GitcgNetCord.slnx`, verify `dotnet ef migrations has-pending-model-changes`, and run xUnit test suites.
6. Update `openspec/config.yaml`, `docs/aci-setup.md`, and `README.md`.
7. Rollback strategy: Revert `Directory.Packages.props`, `src/AppHost/AppHost.cs`, and docs via git; no database schema mutations are introduced unless EF Core 11 requires an explicit migration.
