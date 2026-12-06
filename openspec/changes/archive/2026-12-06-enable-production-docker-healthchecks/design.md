# Design

## Context

See [proposal.md](proposal.md) for motivation. Currently:
- `ServiceDefaults/Extensions.cs` maps `/health` and `/alive` only when `app.Environment.IsDevelopment()` is true.
- `GitcgNetCord.MainApp/Program.cs` calls `app.UseHsts()` (in non-development) and `app.UseHttpsRedirection()`, while `Dockerfile` exposes `8080` (HTTP) and `8081` (HTTPS) and `launchSettings.json` defines `http`, `https`, and SSL-enabled `Container (Dockerfile)` debug profiles.
- `src/GitcgNetCord.MainApp/Dockerfile` uses `mcr.microsoft.com/dotnet/aspnet:11.0-alpine` running as non-root `USER $APP_UID` and has no `HEALTHCHECK` instruction.

## Goals / Non-Goals

**Goals:**
- Expose `/health` and `/alive` in all environments (`Development`, `Production`, etc.) via `ServiceDefaults` and `MainApp`.
- Ensure `/health` returns real-time status without response caching and aborts stalled checks after 5 seconds.
- Serve plain HTTP inside the container without HTTPS redirection or HSTS headers while preserving IDE/VS Code HTTPS debugging profiles.
- Provide a self-contained Docker `HEALTHCHECK` in `Dockerfile` that turns `docker ps` status `unhealthy` when Discord Gateway disconnects or PostgreSQL/Redis fails.

**Non-Goals:**
- Adding authentication or reverse proxy setup to the bot application (the bot connects outbound and assumes ports `8080`/`8081` remain unpublished or behind a TLS-terminating reverse proxy if ever exposed).
- Auto-restarting the container on transient Discord Gateway disconnects (Docker Compose `restart: unless-stopped` surfaces `unhealthy` in `docker ps` without killing the process on `unhealthy`).
- Changing `AppHost` wiring (`WithHttpHealthCheck("/health")` already targets `/health`).

## Decisions

1. **Always map `/health` and `/alive` in `ServiceDefaults`, with `RequestTimeouts` and no `OutputCache`**
   - *Choice*: Remove `if (app.Environment.IsDevelopment())` in `MapDefaultEndpoints()`, register a 5-second `"HealthChecks"` request timeout policy in `AddDefaultHealthChecks()`, call `app.UseRequestTimeouts()` in `Program.cs`, and apply `.WithRequestTimeout("HealthChecks")` to the health check route group.
   - *Rationale*: Aspire's template guards health endpoints behind `IsDevelopment()` and suggests `OutputCache` (10s) to mitigate public DoS. Because this container does not publish ports externally, network isolation already prevents public traffic; omitting `OutputCache` guarantees `/health` immediately reflects `DiscordBotHealthTracker.SetDisconnected()` without up to 10 seconds of stale `200 Healthy` responses, while the 5-second timeout prevents hung DB/Redis checks from stalling probe requests.
   - *Alternatives considered*:
     - Config-gated opt-in (`HealthChecks:Enabled`): rejected as unnecessary complexity when ports are unpublished.
     - Adding `OutputCache`: rejected because stale cached `200` responses delay disconnect detection.

2. **Remove `UseHsts()` and `UseHttpsRedirection()` in `Program.cs`, keep `EXPOSE 8081` and `launchSettings.json`**
   - *Choice*: Delete `app.UseHsts()` and `app.UseHttpsRedirection()` from `GitcgNetCord.MainApp/Program.cs`; leave `EXPOSE 8081` in `Dockerfile` and `launchSettings.json` untouched.
   - *Rationale*: In containerized HTTP-only deployments, `UseHttpsRedirection()` logs a missing-HTTPS-port warning and causes `307` redirects on `http://127.0.0.1:8080/health` if an HTTPS port is ever bound. When TLS is needed for external access, a reverse proxy should terminate TLS and set HSTS. Keeping `EXPOSE 8081` and `launchSettings.json` ensures VS Code / IDE `https` and `Container (Dockerfile)` (`useSSL: true`) debug flows continue binding and serving HTTPS dev certificates normally.
   - *Alternatives considered*:
     - Conditional `UseWhen` bypass only for `/health`: rejected because the user explicitly wants HTTP-only serving in production and reverse-proxy TLS termination.
     - Removing `EXPOSE 8081`: rejected to keep container SSL debugging working out of the box.

3. **Define `HEALTHCHECK` in `Dockerfile` probing `/health` over `127.0.0.1:8080`**
   - *Choice*: Add `HEALTHCHECK --interval=30s --timeout=5s --start-period=45s --retries=3` to `src/GitcgNetCord.MainApp/Dockerfile` probing `http://127.0.0.1:8080/health`. During implementation, verify whether BusyBox `wget` in `mcr.microsoft.com/dotnet/aspnet:11.0-alpine` exits non-zero on HTTP `503`; if BusyBox `wget` is absent or unsuitable, install `curl` (`apk add --no-cache curl`) in the `base` stage before `USER $APP_UID` and use `curl -fsS http://127.0.0.1:8080/health`.
   - *Rationale*: Baking `HEALTHCHECK` into `Dockerfile` ensures every deployment (`docker run`, Compose, UIs) automatically tracks bot + DB + Redis readiness without extra Compose boilerplate, while still allowing Compose overrides. A `45s` start period accommodates the 5-second OpenBao fetch timeout, DB/Redis handshake, and Discord Gateway `READY` handshake.
   - *Alternatives considered*:
     - Documenting `healthcheck:` only in `docker-compose.yml`: rejected because `docker run` and minimal Compose files would lack health status unless users copy the block manually.
     - Probing `/alive` instead of `/health`: rejected because `/alive` only checks `self` and would stay `healthy` even when Discord Gateway is disconnected.

## Risks / Trade-offs

- **[Risk] If a user publishes port `8080` publicly, `/health` and `/alive` become reachable without auth** → **Mitigation**: Keep the explicit warning in `docs/wiki/Self-Hosting-and-Deployment.md` not to publish ports `8080`/`8081` to the public internet (consistent with existing unauthenticated `/api/reports/daily/trigger`), and enforce the 5-second request timeout.
- **[Risk] External auto-heal tools (`autoheal`, Swarm, K8s livenessProbe) pointed at Docker `HEALTHCHECK` would restart the container on transient Discord Gateway disconnects** → **Mitigation**: Document clearly in `docs/wiki/Self-Hosting-and-Deployment.md` that Docker's `HEALTHCHECK` monitors readiness (`/health`) for observability (`docker ps`) under `restart: unless-stopped`, and orchestrators needing pure liveness should probe `/alive`.
- **[Risk] Custom `ASPNETCORE_HTTP_PORTS` overriding port `8080` would break the hardcoded `Dockerfile` `HEALTHCHECK` URL** → **Mitigation**: Document in `Self-Hosting-and-Deployment.md` that changing `ASPNETCORE_HTTP_PORTS` requires overriding `healthcheck` in `docker-compose.yml`.
