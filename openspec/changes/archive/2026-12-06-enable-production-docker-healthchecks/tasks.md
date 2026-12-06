# Tasks

## 1. ServiceDefaults & Request Timeout Wiring

- [x] 1.1 Update `AddDefaultHealthChecks()` in `src/ServiceDefaults/Extensions.cs` to register a 5-second `"HealthChecks"` request timeout policy (`AddRequestTimeouts`) without adding `OutputCache`, and verify `src/ServiceDefaults/ServiceDefaults.csproj` builds cleanly with `dotnet build src/ServiceDefaults/ServiceDefaults.csproj`.
- [x] 1.2 Update `MapDefaultEndpoints()` in `src/ServiceDefaults/Extensions.cs` to remove the `app.Environment.IsDevelopment()` guard and apply `.WithRequestTimeout("HealthChecks")` to `/health` and `/alive` across all environments, and verify via build that no warnings or errors are introduced.

## 2. MainApp HTTP Pipeline & Endpoint Verification

- [x] 2.1 Remove `app.UseHsts()` and `app.UseHttpsRedirection()` from `src/GitcgNetCord.MainApp/Program.cs`, and register `app.UseRequestTimeouts()` in the request pipeline before `app.MapDefaultEndpoints()`, verifying `dotnet build src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj` succeeds.
- [x] 2.2 Add xUnit tests in `tests/GitcgNetCord.MainApp.Tests/HealthChecks/` verifying that `MapDefaultEndpoints()` exposes `/health` (returning 503 when `DiscordBotHealthTracker` is unready and 200 when ready, with no stale caching on disconnect) and `/alive` (returning 200) when `EnvironmentName` is `Production`, and that requests over plain HTTP do not redirect to HTTPS; verify all tests pass via `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`.

## 3. Docker Healthcheck & Self-Hosting Documentation

- [x] 3.1 Verify HTTP probe tooling availability in `mcr.microsoft.com/dotnet/aspnet:11.0-alpine` (BusyBox `wget` non-zero exit behavior on HTTP 503, or install `curl` via `apk add --no-cache curl` in `base` before `USER $APP_UID`) and add `HEALTHCHECK --interval=30s --timeout=5s --start-period=45s --retries=3` probing `http://127.0.0.1:8080/health` to `src/GitcgNetCord.MainApp/Dockerfile` while preserving `EXPOSE 8081`; verify by building the Docker image and confirming `docker inspect` / container status reports `healthy` when ready and `unhealthy` on readiness failure (or verify Dockerfile syntax/build if Docker daemon is running).
- [x] 3.2 Update `docs/wiki/Self-Hosting-and-Deployment.md` to replace the outdated `Development`-only `/health` note with documentation explaining the built-in Docker `HEALTHCHECK` (`/health` transitions to `unhealthy` on Discord Gateway disconnect or DB/Redis failure), the HTTP-only container behavior behind a reverse proxy, the `ASPNETCORE_HTTP_PORTS` override note, and the warning not to publish ports `8080`/`8081` publicly; verify links and Markdown formatting are consistent with the wiki.

## 4. Final Test Suite Verification

- [x] 4.1 Run the full `GitcgNetCord.MainApp.Tests` suite (and solution build) using `run-tests` (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` and `dotnet build GitcgNetCord.slnx --no-restore`) and confirm zero errors and 100% passing tests.
