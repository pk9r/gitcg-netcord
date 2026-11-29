# Tasks

## 1. Remove Redundant Package Reference

- [x] 1.1 Remove `<PackageReference Include="Microsoft.Extensions.DependencyInjection.Abstractions" />` from `src/HoyolabHttpClient/HoyolabHttpClient.csproj` and verify `dotnet build src/HoyolabHttpClient/HoyolabHttpClient.csproj --no-incremental` succeeds with zero `NU1510` warnings.
- [x] 1.2 Remove `<PackageVersion Include="Microsoft.Extensions.DependencyInjection.Abstractions" Version="11.0.0" />` from `Directory.Packages.props` and verify `dotnet restore GitcgNetCord.slnx --force` completes with zero warnings.

## 2. Solution Build & Test Verification

- [x] 2.1 Build the full solution (`dotnet build GitcgNetCord.slnx --no-incremental`) and verify `0 Warning(s), 0 Error(s)`.
- [x] 2.2 Run and pass the xUnit test suites (`tests/GitcgNetCord.MainApp.Tests` and `tests/GitcgSkia.Tests`) using `dotnet test` (via `run-tests` guidance from `dotnet-test`) to confirm no regressions.
