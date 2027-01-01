> 🌐 **English**

# Self-Hosting & Deployment (Docker)

This guide covers deploying **gitcg-netcord** (**Fischl TCG Bot**) on a **Bot Server** using the pre-built Docker image published to GitHub Container Registry (`ghcr.io/pk9r/gitcg-netcord`), connecting to a separate **PostgreSQL** and **Redis** server.

> **Prerequisite:** Provision PostgreSQL (`18+`), Redis, and apply the database schema **before** starting the bot container. Follow [Database & Redis Setup](Database-and-Redis-Setup) first.
>
> Looking to run the full distributed solution locally from source for development? See the [Development section in `README.md`](https://github.com/pk9r/gitcg-netcord#6-%EF%B8%8F-development).

---

## 1. Prerequisites

- **Prepared Database & Cache Server**: PostgreSQL (`18+`) with schema migrations applied and Redis reachable over your private network from the Bot Server (see [Database & Redis Setup](Database-and-Redis-Setup)).
- **Docker Engine** & **Docker Compose** on the Bot Server (`linux/amd64` host or compatible runtime).
- **A Discord Bot application** created in the [Discord Developer Portal](https://discord.com/developers/applications).

### Discord Developer Portal Setup

1. Create a new application (or select an existing one) and open the **Bot** tab.
2. Reset/copy the **Bot Token** — this will be supplied via `Discord__Token` (or stored in OpenBao).
3. Under **Privileged Gateway Intents**, enable **all three** intents:
   - **Presence Intent**
   - **Server Members Intent**
   - **Message Content Intent**
   *(Required because the bot registers `GatewayIntents.All` at startup.)*
4. Under **OAuth2 → URL Generator**, select scopes `bot` and `applications.commands`, grant the permissions your server features need (viewing channels, sending messages/embeds/files, adding reactions, creating/managing public threads, reading message history), and invite the bot to your server. *(**`Add Reactions`** is required for auto-decoding/scanning reactions `🔍` → `✅` / `❌` in registered `/server cardcode` channels.)*

---

## 2. Docker Images & Runtime Overview

Starting in `v3.0.0`, the deployment consists of standalone container images sharing PostgreSQL and Redis (so bot updates no longer interrupt periodic match polling or expose internal operational APIs). Starting in `v4.0.0` / `tracker-v2.0.0`, `MatchTracker` publishes newly recorded match events to Redis Streams and `MainApp` handles Skia card rendering and Discord notification delivery:

1. **Bot (`GitcgNetCord.MainApp`)** — published by [`.github/workflows/docker-release.yml`](https://github.com/pk9r/gitcg-netcord/blob/main/.github/workflows/docker-release.yml) for slash commands, `/dashboard`, interactions, SkiaSharp image rendering, match-notification stream consumption and Discord delivery, HoYoLAB web auth (`/auth/hoyolab`), and daily/version snapshots.
2. **MatchTracker (`GitcgNetCord.MatchTracker`)** — published by [`.github/workflows/tracker-release.yml`](https://github.com/pk9r/gitcg-netcord/blob/main/.github/workflows/tracker-release.yml) as a lightweight Discord-free polling worker for periodic HoYoLAB match-tracking detection and PostgreSQL/Redis-Stream event publishing (`/tcg-track`). *(Optional only if you do not enable `/tcg-track` polling.)*
3. **InternalApi (`GitcgNetCord.InternalApi`)** — published by [`.github/workflows/internal-api-release.yml`](https://github.com/pk9r/gitcg-netcord/blob/main/.github/workflows/internal-api-release.yml) as an optional Gateway-free internal HTTP service hosting `POST /api/reports/daily/trigger` (`DailyReportEndpoints.cs`) and `Development`-only OpenAPI/Scalar docs.

| Property | Bot (`MainApp`) | MatchTracker (`MatchTracker`) | InternalApi (`InternalApi`) |
| :--- | :--- | :--- | :--- |
| **Registry Image** | `ghcr.io/pk9r/gitcg-netcord` | `ghcr.io/pk9r/gitcg-netcord-tracker` | `ghcr.io/pk9r/gitcg-netcord-internal-api` |
| **Tags** | `release-v<major>.<minor>.<patch>` (recommended to pin) or `latest` | `tracker-v<major>.<minor>.<patch>` (recommended to pin) or `latest` | `internal-api-v<major>.<minor>.<patch>` (recommended to pin) or `latest` |
| **Architecture** | `linux/amd64` | `linux/amd64` | `linux/amd64` |
| **Base Runtime** | `mcr.microsoft.com/dotnet/aspnet:11.0-alpine` | `mcr.microsoft.com/dotnet/aspnet:11.0-alpine` | `mcr.microsoft.com/dotnet/aspnet:11.0-alpine` |
| **Container User** | Non-root (`$APP_UID`) | Non-root (`$APP_UID`) | Non-root (`$APP_UID`) |
| **Exposed Ports** | `8080` (HTTP), `8081` (HTTPS) | `8080` (HTTP), `8081` (HTTPS) | `8080` (HTTP), `8081` (HTTPS) |
| **Discord Connection** | Gateway WebSocket + REST | None (publishes match events to Redis Streams) | REST only (no Gateway WebSocket) |

Native SkiaSharp rendering assets (`SkiaSharp.NativeAssets.Linux.NoDependencies`) are bundled in the `MainApp` image, so no extra system graphics packages are required.

---

## 3. Configuration & Environment Variables

Configuration is loaded using standard ASP.NET Core configuration providers (environment variables using `__` as the hierarchy separator) plus an optional OpenBao KV v2 provider loaded early during startup.

### Required Configuration

| Environment Variable | OpenBao / JSON Key | Description |
| :--- | :--- | :--- |
| `Discord__Token` | `Discord:Token` | **Required (`bot` & `internal-api`).** Discord bot token. Startup fails fast with an `InvalidOperationException` if missing or empty. *(Not required by `match-tracker`.)* |
| `ConnectionStrings__gitcgnetcorddb` | `ConnectionStrings:gitcgnetcorddb` | **Required.** Npgsql PostgreSQL connection string pointing to your Database Server. See [Connection String Formats](Database-and-Redis-Setup#3-connection-string-formats-for-the-bot-server). |
| `ConnectionStrings__redis` | `ConnectionStrings:redis` | **Required.** StackExchange.Redis connection string pointing to your Redis server. See [Connection String Formats](Database-and-Redis-Setup#3-connection-string-formats-for-the-bot-server). |

### Optional Configuration

| Environment Variable | Description |
| :--- | :--- |
| `ASPNETCORE_ENVIRONMENT` | Standard ASP.NET Core environment name (defaults to `Production` in container images). |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Optional OpenTelemetry OTLP collector endpoint for metrics, logs, and traces. |
| `Discord__OperatorUserIds__0` *(and `__1`, ...)* | Optional Discord user IDs (or comma-separated string) authorized to run operator commands like `/update-emojis` in addition to the Discord application owner and accepted team members (`bot` only). |
| `Discord__DevRoleId` | Optional guild role ID authorized to run operator commands inside a guild (`bot` only, defaults to `1236343128336629780`). |
| `MatchTracking__PollingIntervalMinutes` | Interval in minutes between HoYoLAB match-tracking polling cycles (`1`–`1440`, default `5`, used by `match-tracker`). |
| `MatchTracking__AccountThrottleMs` | Delay in milliseconds between consecutive tracked accounts during a poll cycle (`0`–`60000`, default `1500`, used by `match-tracker`). |
| `MatchTracking__WhitelistedMatchTypes__0` *(and `__1`, `__2`, ...)* | Optional override for statistics-eligible `MatchType` values (defaults to `Matching Mode`, `Arena of Champions`, `Teammate Invitation`; keep identical across `bot` and `match-tracker` if customized). |
| `HoyolabWebAuth__PublicBaseUrl` | Optional public HTTPS base URL for `MainApp` (for example `https://bot.example.com`, `bot` only). When set, `/hoyolab add` enables the **Login with Password (Web)** flow (`/auth/hoyolab`) behind your HTTPS reverse proxy; when omitted, `/hoyolab add` opens the manual token modal directly. |
| `HoyolabWebAuth__SessionTtlMinutes` | Optional lifetime in minutes for single-use web login links (`1`–`60`, default `5`, `bot` only). |
| `HoyolabWebAuth__MaxLoginAttemptsPerSession` | Optional maximum login/OTP verification attempts per single-use link (`1`–`20`, default `5`, `bot` only). |
| `HoyolabWebAuth__UserRateLimitMaxAttempts` | Optional per-Discord-user web login attempt limit within the rate-limit window (`1`–`100`, default `10`, `bot` only). |
| `HoyolabWebAuth__UserRateLimitWindowMinutes` | Optional per-Discord-user rate-limit window in minutes (`1`–`120`, default `10`, `bot` only). |
| `ForwardedHeaders__TrustPrivateNetworks` | Optional boolean (`true`/`false`, default `true`, `bot` only). Trusts private/Docker subnets (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, `fc00::/7`) in addition to loopback defaults; set to `false` for strict allowlist mode. |
| `ForwardedHeaders__KnownIPNetworks__0` *(and `__1`, ...)* | Optional explicit trusted reverse-proxy CIDR ranges (`bot` only, e.g., `172.18.0.0/16`). Validated at startup. |
| `ForwardedHeaders__KnownProxies__0` *(and `__1`, ...)* | Optional explicit trusted reverse-proxy IP addresses (`bot` only, e.g., `172.18.0.2`). Validated at startup. |
| `ForwardedHeaders__ForwardLimit` | Optional maximum number of proxy hops processed from `X-Forwarded-For` (`>= 1`, default `1`, `bot` only). Increase for multi-hop trusted proxy chains. |
| `DeckImageScanner__MaxFileSizeBytes` | Optional maximum attachment size accepted by `/deck-scan`, `Scan Deck Image`, and card-code auto-scan (`bot` only, default `10485760` / 10 MB). |
| `DeckImageScanner__MaxDimensionPx` | Optional maximum image width/height allowed before decode (`bot` only, default `4096`). |
| `DeckImageScanner__ConfidenceThreshold` | Optional minimum similarity score (`0`–`1`, default `0.80`) before a scanned card slot is flagged for review (`bot` only). |
| `DeckImageScanner__MinScoreMargin` | Optional minimum gap between top-1 and top-2 candidate scores (`0`–`1`, default `0.03`) before a slot is flagged for review (`bot` only). |
| `DeckImageScanner__MaxConcurrentArtworkDownloads` | Optional max concurrent HoYoLAB artwork downloads during fingerprint index warmup/rebuild (`bot` only, default `6`). |
| `DeckImageScanner__MaxAttachmentsPerMessage` | Optional max image attachments scanned per message (`bot` only, default `4`). |
| `DeckImageScanner__FingerprintCacheTtl` | Optional distributed cache TTL for the card fingerprint index (`bot` only, default `1.00:00:00` / 1 day). `MainApp` pre-configures `HybridCacheOptions.MaximumPayloadBytes = 8 MiB` to store the full serialized index. |

*(Note: Auto-decoding card-code channels are persisted in PostgreSQL and managed dynamically per server via `/server cardcode add|remove|list`; `CardCodeModuleOptions:CardCodeChannels` is obsolete and unused.)*

### Optional: OpenBao / HashiCorp Vault KV v2 Secrets

Instead of placing `Discord__Token` or database/Redis connection strings directly in plain environment variables on the Bot Server, you can store them in an **OpenBao** (or HashiCorp Vault) **KV v2** secrets engine.

At startup (`AddOpenBaoConfiguration()`), the bot reads secrets from OpenBao **before** `ValidateDiscordConfiguration()` runs:

- Store keys in KV v2 using `:` as the hierarchy delimiter (for example: `"Discord:Token"`, `"ConnectionStrings:gitcgnetcorddb"`, `"ConnectionStrings:redis"`).
- **AppRole authentication is recommended for production** and takes precedence over a static token if both are configured.
- **Incomplete AppRole credentials fail fast**: providing only one of `OPENBAO_ROLE_ID` or `OPENBAO_SECRET_ID` throws an `InvalidOperationException` even if `OPENBAO_TOKEN` is also present.
- **Fail-fast & 5-second timeout**: When `OPENBAO_ADDR` (or `VAULT_ADDR`) and credentials are configured, any unreachable server, timeout (> 5s), or `403`/`400` authentication error aborts startup immediately. If `OPENBAO_ADDR` is omitted, OpenBao retrieval is skipped.

| Variable | Fallback | Default | Purpose |
| :--- | :--- | :--- | :--- |
| `OPENBAO_ADDR` | `VAULT_ADDR` | *(none)* | OpenBao server URL (e.g., `https://openbao.example.com`). Required to enable OpenBao. |
| `OPENBAO_ROLE_ID` | `VAULT_ROLE_ID` | *(none)* | AppRole Role ID (preferred auth mode). |
| `OPENBAO_SECRET_ID` | `VAULT_SECRET_ID` | *(none)* | AppRole Secret ID (must be paired with `OPENBAO_ROLE_ID`). |
| `OPENBAO_APPROLE_MOUNT` | `VAULT_APPROLE_MOUNT` | `approle` | AppRole auth mount point. |
| `OPENBAO_TOKEN` | `VAULT_TOKEN` | *(none)* | Static token auth (used only when AppRole credentials are absent). |
| `OPENBAO_NAMESPACE` | `VAULT_NAMESPACE` | *(none)* | Optional namespace sent via `X-Vault-Namespace` header. |
| `OPENBAO_MOUNT` | `VAULT_MOUNT` | `secret` | KV v2 secrets engine mount point. |
| `OPENBAO_PATH` | `VAULT_PATH` | `bot` | Secret path within the KV v2 mount. |

---

## 4. Example Docker Compose (Bot Server)

On your **Bot Server**, create a `docker-compose.yml` running both `bot` and `match-tracker` services and pointing them to your separate Database & Redis server (adjust the pinned image tags, `<db-server-ip>`, credentials, and optional OpenBao variables as needed):

```yaml
x-shared-env: &shared-env
  ASPNETCORE_ENVIRONMENT: Production
  Discord__Token: "<your-discord-bot-token>"
  ConnectionStrings__gitcgnetcorddb: "Host=<db-server-ip>;Port=5432;Database=gitcgnetcord;Username=gitcgnetcord;Password=<pg-password>;Ssl Mode=Require"
  ConnectionStrings__redis: "<db-server-ip>:6379,password=<redis-password>,abortConnect=false"
  # Optional OpenBao KV v2 (omit Discord__Token / ConnectionStrings__* above if stored in OpenBao):
  # OPENBAO_ADDR: "https://openbao.example.com"
  # OPENBAO_ROLE_ID: "<role-id>"
  # OPENBAO_SECRET_ID: "<secret-id>"
  # OPENBAO_MOUNT: "secret"
  # OPENBAO_PATH: "bot"

services:
  bot:
    image: ghcr.io/pk9r/gitcg-netcord:latest
    restart: unless-stopped
    environment:
      <<: *shared-env

  match-tracker:
    image: ghcr.io/pk9r/gitcg-netcord-tracker:latest
    restart: unless-stopped
    environment:
      <<: *shared-env
```

*(Running everything on a single host instead? Combine the `postgres` and `redis` services from [Database & Redis Setup](Database-and-Redis-Setup#option-a-docker-compose-on-the-database-server) into the same Compose file using `Host=postgres` and `redis:6379`, and remove host port bindings for `5432`/`6379`.)*

### Startup Sequence

1. Confirm PostgreSQL and Redis are running on the Database Server and that EF Core migrations have been applied via SQL script ([Database & Redis Setup — Schema Migrations](Database-and-Redis-Setup#4-database-schema-migrations)).
2. Start the containers on the Bot Server and inspect logs:
   ```bash
   docker compose up -d
   docker compose logs -f bot match-tracker
   ```
3. Once the bot is `READY`, run `/update-emojis` in Discord (as the bot application owner, an accepted team member, or a configured operator) to upload character and system icons as Discord Application Emojis.

---

## 5. Security & Operational Notes

- **Initial Emoji Sync & Patch Updates (`/update-emojis`)**:
  - **When to run**: Run `/update-emojis` once after initial bot deployment and again after any Genshin Impact Genius Invokation TCG version update that adds new character cards.
  - **Authorization**: Allowed for the Discord application owner and accepted Discord team members (in guilds or DMs), any user IDs configured under `Discord__OperatorUserIds`, and guild members holding `Discord__DevRoleId`.
  - **Rate-limit & batch safety**: Missing icons are deduplicated by name and uploaded with bounded concurrency (`4` concurrent requests) alongside NetCord's built-in REST rate-limit retries, and the completion response is capped within Discord's 2,000-character limit.
  - **Cache & historical message behavior**: Completing `/update-emojis` immediately invalidates the shared `HybridCache` entries (`discord:application_emojis` and `card-roles:*`), so newly sent match-tracking notifications, `/tcg-track` embeds, and daily reports resolve the new emojis right away without waiting for the 1-hour cache expiration. Previously posted Discord messages showing literal `:question:` text (and historical `TrackedMatches` rows recorded with `CardId = 0` before HoYoLAB card metadata existed) are **not** retroactively rewritten.

- **Resource sizing & startup fingerprint warmup (`v4.1.0+`).**
  On startup, `DeckFingerprintWarmupWorker` warms the shared `en-us` deck scanner card fingerprint index once in the background without blocking `/alive`, `/health`, or Discord Gateway login (skipped in `--seed` mode).
  - **Cold Redis warmup** downloads and indexes all official HoYoLAB role and action cards (~149 roles + ~493 actions in ~11–25s depending on network), peaking around **`~700 MiB` RAM** in `MainApp` and caching ~642 raw PNG artworks plus the ~2.6 MiB fingerprint index in Redis (**`~370–380 MiB`** Redis memory).
  - **Warm restart** (existing Redis key `deck-scanner:fingerprints:{signature}`, TTL 1 day) completes in **`~127 ms`** with **`~92 MiB` RAM** in `MainApp`.
  - Recommended minimums: **`1 GiB` RAM** for `bot` (`MainApp`) and **`512 MiB–1 GiB` RAM** for Redis (avoid tight `mem_limit: 512m` on `bot`).
  - Partial builds (when any artwork fails to download/decode) log a warning and are **not** cached long-term in Redis so the next scan/restart retries cleanly.
- **Do NOT expose internal container ports (`8080` or `8081`) directly to the public internet.**
  All services expose `/health` and `/alive` without built-in authentication, and `GitcgNetCord.InternalApi` additionally hosts `POST /api/reports/daily/trigger` (`DailyReportEndpoints.cs`) without built-in authentication. Keep `bot`, `match-tracker`, and `internal-api` ports unpublished in `docker-compose.yml` (only expose `MainApp`'s `/auth/hoyolab` paths via an HTTPS reverse proxy when `HoyolabWebAuth__PublicBaseUrl` is enabled), and restrict `internal-api` strictly to `127.0.0.1` or a private internal network.
- **Built-in Docker `HEALTHCHECK` (`/health` and `/alive`).**
  In `ServiceDefaults/Extensions.cs`, `MapDefaultEndpoints()` exposes `/health` (readiness) and `/alive` (liveness) across all environments with a 5-second request timeout and no response caching. All Docker images define a `HEALTHCHECK` probing `http://127.0.0.1:8080/health` every 30s (`--start-period=45s --retries=3`): `bot` reports `healthy` once the Discord Gateway is `READY` and PostgreSQL/Redis pass (transitioning to `unhealthy` if the Gateway disconnects or a dependency fails), while `match-tracker` and `internal-api` report `healthy` based on process readiness and PostgreSQL/Redis connectivity. With `restart: unless-stopped`, Docker updates the container status without killing the process; if you attach an external auto-restart watchdog (`autoheal`, Swarm, or Kubernetes `livenessProbe`), probe `/alive` for process liveness instead of `/health`. If you override the HTTP port via `ASPNETCORE_HTTP_PORTS`, override `healthcheck` in `docker-compose.yml` to match.
- **HTTP-only internal serving (no HTTPS redirection).**
  `Program.cs` does not call `UseHttpsRedirection()` or `UseHsts()`, so internal probes and endpoints serve plain HTTP directly without redirect warnings. If you expose any HTTP endpoints beyond the host, terminate TLS and enforce HSTS at a reverse proxy.
- **Reverse proxy & Blazor WebSocket forwarding (when `HoyolabWebAuth__PublicBaseUrl` is set).**
  The `/auth/hoyolab` page runs on Blazor Interactive Server with Fluent UI static assets and maintains a SignalR circuit over `/_blazor`:
  - Configure your reverse proxy (Nginx, Caddy, Cloudflare Tunnel, Tailscale Serve, etc.) to terminate HTTPS and forward `X-Forwarded-For` and `X-Forwarded-Proto` (`Program.cs` enables `UseForwardedHeaders()`).
  - By default (`ForwardedHeaders__TrustPrivateNetworks=true`), `MainApp` preserves loopback defaults and trusts private/Docker bridge networks (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, `fc00::/7`) with `ForwardLimit=1`, so containerized reverse proxies on Docker bridge networks preserve per-client `"hoyolab-web-auth"` rate-limit buckets and `HTTPS` scheme detection (`Request.IsHttps` / `Secure` antiforgery cookies) automatically.
  - **Multi-hop proxies**: If traffic passes through multiple trusted proxies before reaching `MainApp`, set `ForwardedHeaders__ForwardLimit` to the trusted hop count (for example, `2`) and add any non-private upstream proxy CIDRs or IPs via `ForwardedHeaders__KnownIPNetworks__0` / `ForwardedHeaders__KnownProxies__0`.
  - **Strict allowlist mode**: On shared or untrusted private networks, set `ForwardedHeaders__TrustPrivateNetworks=false` and explicitly list only your reverse proxy IPs or CIDRs via `ForwardedHeaders__KnownProxies__0` / `ForwardedHeaders__KnownIPNetworks__0` (loopback defaults remain trusted).
  - Forward WebSocket upgrade headers (`Upgrade` and `Connection: upgrade`) for `/_blazor`, and allow static asset paths needed by the login page (`/auth/hoyolab`, `/_blazor`, `/_framework/`, `/_content/`, `/js/`, `/app.css`, `/GitcgNetCord.MainApp.styles.css`).
  - Keep `/api/*`, `/health`, and `/alive` unexposed on public proxies so internal operational endpoints remain private.

---

## 6. Upgrading to a New Release

1. Review [`CHANGELOG.md`](https://github.com/pk9r/gitcg-netcord/blob/main/CHANGELOG.md) and the GitHub Release notes for breaking changes or configuration updates.
2. **On the Database Server**, back up PostgreSQL and apply any new SQL migrations from the matching release tag/commit (see [Database & Redis Setup](Database-and-Redis-Setup#4-database-schema-migrations)).
3. **On the Bot Server**, pull the target image tag(s) (e.g., `release-v4.1.0` or `latest`) and recreate the updated service(s):
   ```bash
   docker compose pull bot match-tracker
   docker compose up -d bot match-tracker
   ```
   *(For **`release-v4.1.0`**, only `bot` needs to be recreated — `match-tracker` stays on `tracker-v2.0.0`, `internal-api` stays on `internal-api-v1.0.0`, and no database migration is required: `docker compose pull bot && docker compose up -d bot`.)*
4. **Post-upgrade check & rollback (`release-v4.1.0`)**: Confirm `bot` logs `Deck scanner fingerprint warmup completed` without `MaximumPayloadBytes` or `Skipping long-term cache write` errors. To roll back `MainApp` if needed, pin `ghcr.io/pk9r/gitcg-netcord:release-v4.0.1` and run `docker compose pull bot && docker compose up -d bot`.
