# Proposal

## Why

`/health` and `/alive` are currently only mapped when `ASPNETCORE_ENVIRONMENT` is `Development` (`ServiceDefaults/Extensions.cs`), causing Docker production deployments to receive `404 Not Found` when probing `/health`. Because this bot operates outbound-only without publishing HTTP/HTTPS ports publicly, enabling real-time health endpoints in all environments and wiring a Docker `HEALTHCHECK` in `Dockerfile` allows `docker ps` to accurately surface `unhealthy` whenever the Discord Gateway disconnects or PostgreSQL/Redis become unavailable.

## What Changes

- Expose `/health` and `/alive` in all hosting environments (including `Production`) in `ServiceDefaults`, protected with a bounded request timeout (5 seconds) and without response caching so readiness state stays real-time.
- Remove `app.UseHttpsRedirection()` and `app.UseHsts()` from `GitcgNetCord.MainApp` so the application serves plain HTTP inside the container (assuming a reverse proxy handles TLS if ever exposed), while retaining `EXPOSE 8081` in `Dockerfile` and `launchSettings.json` profiles for VS Code / IDE SSL debugging.
- Add a container `HEALTHCHECK` instruction to `src/GitcgNetCord.MainApp/Dockerfile` probing `http://127.0.0.1:8080/health` so Docker tracks real-time bot, PostgreSQL, and Redis readiness.
- Update `docs/wiki/Self-Hosting-and-Deployment.md` to document production health checks, the `healthy`/`unhealthy` behavior on Discord Gateway disconnects, and the continued requirement not to publish ports `8080`/`8081` publicly.

## Capabilities

### New Capabilities

*(None)*

### Modified Capabilities

- `bot-readiness-monitoring`: Require `/health` and `/alive` endpoints to be exposed across all environments (not `Development`-only) with bounded request timeout, uncached real-time readiness evaluation, HTTP-only internal serving without HTTPS redirection, and container-level `HEALTHCHECK` readiness monitoring.

## Impact

- **No new infrastructure required**: No new databases, caches, or Aspire AppHost resources are added; existing PostgreSQL, Redis, and `AppHost` `WithHttpHealthCheck("/health")` wiring remain unchanged.
- **Affected projects & files**:
  - `src/ServiceDefaults/Extensions.cs` (`AddDefaultHealthChecks`, `MapDefaultEndpoints`)
  - `src/GitcgNetCord.MainApp/Program.cs` (remove `UseHsts` and `UseHttpsRedirection`, add request timeout middleware)
  - `src/GitcgNetCord.MainApp/Dockerfile` (add `HEALTHCHECK` targeting `http://127.0.0.1:8080/health`)
  - `docs/wiki/Self-Hosting-and-Deployment.md` (security & operational notes for production Docker health checks)
  - `tests/GitcgNetCord.MainApp.Tests/` (tests verifying `/health` and `/alive` mapping and timeout behavior in `Production`)
