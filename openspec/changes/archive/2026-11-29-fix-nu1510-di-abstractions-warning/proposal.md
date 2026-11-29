# Proposal

## Why

Building the solution on .NET 11 emits NuGet warning `NU1510` in `src/HoyolabHttpClient/HoyolabHttpClient.csproj` because `Microsoft.Extensions.DependencyInjection.Abstractions` is now bundled in the `Microsoft.NETCore.App` shared framework (`11.0.0`). Removing this redundant direct package reference eliminates the build warning and keeps central package management clean.

## What Changes

- Remove `<PackageReference Include="Microsoft.Extensions.DependencyInjection.Abstractions" />` from `src/HoyolabHttpClient/HoyolabHttpClient.csproj`.
- Remove `<PackageVersion Include="Microsoft.Extensions.DependencyInjection.Abstractions" Version="11.0.0" />` from `Directory.Packages.props`, as no project in the solution directly references it after this change.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. This is a build dependency cleanup that preserves all runtime behavior and public APIs; no functional requirements change (`skip_specs: true`).

## Impact

- **Affected Files**:
  - `src/HoyolabHttpClient/HoyolabHttpClient.csproj`
  - `Directory.Packages.props`
- **Infrastructure Requirements**: None (no new databases, caches, or Aspire AppHost resources).
- **APIs / Dependencies**: `Microsoft.Extensions.DependencyInjection.Abstractions` continues to be resolved from the `net11.0` `Microsoft.NETCore.App` shared framework. Downstream projects referencing `HoyolabHttpClient` (`GitcgNetCord.MainApp`, `GitcgPainter`, `GitcgSharp.Shared`, `GitcgSkia`) are unaffected.
- **Breaking Changes**: None.
