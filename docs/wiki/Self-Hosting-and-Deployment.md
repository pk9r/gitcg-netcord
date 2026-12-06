> 🌐 **English**

# Self-Hosting & Deployment (Docker)

This guide covers deploying **gitcg-netcord** (**Fischl TCG Bot**) on a **Bot Server** using the pre-built Docker image published to GitHub Container Registry (`ghcr.io/pk9r/gitcg-netcord`), connecting to a separate **PostgreSQL** and **Redis** server.

> **Prerequisite:** Provision PostgreSQL (`17.x`), Redis, and apply the database schema **before** starting the bot container. Follow [Database & Redis Setup](Database-and-Redis-Setup) first.
>
> Looking to run the full distributed solution locally from source for development? See the [Development section in `README.md`](https://github.com/pk9r/gitcg-netcord#6-%EF%B8%8F-development).

---

## 1. Prerequisites

- **Prepared Database & Cache Server**: PostgreSQL (`17.x`) with schema migrations applied and Redis reachable over your private network from the Bot Server (see [Database & Redis Setup](Database-and-Redis-Setup)).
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
4. Under **OAuth2 → URL Generator**, select scopes `bot` and `applications.commands`, grant the permissions your server features need (viewing channels, sending messages/embeds/files, creating/managing public threads, reading message history), and invite the bot to your server.

---

## 2. Docker Image & Runtime Overview

Pre-built images are published by [`.github/workflows/docker-release.yml`](https://github.com/pk9r/gitcg-netcord/blob/main/.github/workflows/docker-release.yml) to GitHub Container Registry:

| Property | Value |
| :--- | :--- |
| **Registry Image** | `ghcr.io/pk9r/gitcg-netcord` |
| **Tags** | `release-v<major>.<minor>.<patch>` (recommended to pin) or `latest` (stable non-prerelease releases) |
| **Architecture** | `linux/amd64` |
| **Base Runtime** | `mcr.microsoft.com/dotnet/aspnet:11.0-alpine` |
| **Container User** | Non-root (`$APP_UID`) |
| **Exposed Ports** | `8080` (HTTP), `8081` (HTTPS) |

Native SkiaSharp rendering assets (`SkiaSharp.NativeAssets.Linux.NoDependencies`) are bundled in the image, so no extra system graphics packages are required.

---

## 3. Configuration & Environment Variables

Configuration is loaded using standard ASP.NET Core configuration providers (environment variables using `__` as the hierarchy separator) plus an optional OpenBao KV v2 provider loaded early during startup.

### Required Configuration

| Environment Variable | OpenBao / JSON Key | Description |
| :--- | :--- | :--- |
| `Discord__Token` | `Discord:Token` | **Required.** Discord bot token. Startup fails fast with an `InvalidOperationException` if missing or empty. |
| `ConnectionStrings__gitcgnetcorddb` | `ConnectionStrings:gitcgnetcorddb` | **Required.** Npgsql PostgreSQL connection string pointing to your Database Server. See [Connection String Formats](Database-and-Redis-Setup#3-connection-string-formats-for-the-bot-server). |
| `ConnectionStrings__redis` | `ConnectionStrings:redis` | **Required.** StackExchange.Redis connection string pointing to your Redis server. See [Connection String Formats](Database-and-Redis-Setup#3-connection-string-formats-for-the-bot-server). |

### Optional Configuration

| Environment Variable | Description |
| :--- | :--- |
| `ASPNETCORE_ENVIRONMENT` | Standard ASP.NET Core environment name (defaults to `Production` in container images). |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Optional OpenTelemetry OTLP collector endpoint for metrics, logs, and traces. |
| `Discord__OperatorUserIds__0` *(and `__1`, ...)* | Optional Discord user IDs (or comma-separated string) authorized to run operator commands like `/update-emojis` in addition to the Discord application owner and accepted team members. |
| `Discord__DevRoleId` | Optional guild role ID authorized to run operator commands inside a guild (defaults to `1236343128336629780`). |
| `MatchTracking__PollingIntervalMinutes` | Interval in minutes between HoYoLAB match-tracking polling cycles (`1`–`1440`, default `5`). |
| `MatchTracking__AccountThrottleMs` | Delay in milliseconds between consecutive tracked accounts during a poll cycle (`0`–`60000`, default `1500`). |
| `MatchTracking__WhitelistedMatchTypes__0` *(and `__1`, `__2`, ...)* | Optional override for statistics-eligible `MatchType` values (defaults to `Matching Mode`, `Arena of Champions`, `Teammate Invitation`). |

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

On your **Bot Server**, create a `docker-compose.yml` running only the `bot` service and pointing it to your separate Database & Redis server (adjust the pinned image tag, `<db-server-ip>`, credentials, and optional OpenBao variables as needed):

```yaml
services:
  bot:
    image: ghcr.io/pk9r/gitcg-netcord:latest
    restart: unless-stopped
    environment:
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
```

*(Running everything on a single host instead? Combine the `postgres` and `redis` services from [Database & Redis Setup](Database-and-Redis-Setup#option-a-docker-compose-on-the-database-server) into the same Compose file using `Host=postgres` and `redis:6379`, and remove host port bindings for `5432`/`6379`.)*

### Startup Sequence

1. Confirm PostgreSQL and Redis are running on the Database Server and that EF Core migrations have been applied via SQL script ([Database & Redis Setup — Schema Migrations](Database-and-Redis-Setup#4-database-schema-migrations)).
2. Start the bot container on the Bot Server and inspect logs:
   ```bash
   docker compose up -d
   docker compose logs -f bot
   ```
3. Once the bot is `READY`, run `/update-emojis` in Discord (as the bot application owner, an accepted team member, or a configured operator) to upload character and system icons as Discord Application Emojis.

---

## 5. Security & Operational Notes

- **Initial Emoji Sync & Patch Updates (`/update-emojis`)**:
  - **When to run**: Run `/update-emojis` once after initial bot deployment and again after any Genshin Impact Genius Invokation TCG version update that adds new character cards.
  - **Authorization**: Allowed for the Discord application owner and accepted Discord team members (in guilds or DMs), any user IDs configured under `Discord__OperatorUserIds`, and guild members holding `Discord__DevRoleId`.
  - **Rate-limit & batch safety**: Missing icons are deduplicated by name and uploaded with bounded concurrency (`4` concurrent requests) alongside NetCord's built-in REST rate-limit retries, and the completion response is capped within Discord's 2,000-character limit.
  - **Cache & historical message behavior**: Completing `/update-emojis` immediately invalidates the shared `HybridCache` entries (`discord:application_emojis` and `card-roles:*`), so newly sent match-tracking notifications, `/tcg-track` embeds, and daily reports resolve the new emojis right away without waiting for the 1-hour cache expiration. Previously posted Discord messages showing literal `:question:` text (and historical `TrackedMatches` rows recorded with `CardId = 0` before HoYoLAB card metadata existed) are **not** retroactively rewritten.

- **Do NOT expose ports `8080` or `8081` to the public internet.**
  The web host maps `/health`, `/alive`, and `POST /api/reports/daily/trigger` (`DailyReportEndpoints.cs`) without built-in authentication. Leave container ports unpublished in `docker-compose.yml` (the Discord bot connects outbound over WebSocket/HTTPS and needs no inbound public ports), or restrict access strictly to `127.0.0.1` / a private network behind an authenticating reverse proxy.
- **Built-in Docker `HEALTHCHECK` (`/health` and `/alive`).**
  In `ServiceDefaults/Extensions.cs`, `MapDefaultEndpoints()` exposes `/health` (readiness) and `/alive` (liveness) across all environments with a 5-second request timeout and no response caching. The Docker image defines a `HEALTHCHECK` probing `http://127.0.0.1:8080/health` every 30s (`--start-period=45s --retries=3`), so `docker ps` reports `healthy` once the Discord Gateway is `READY` and PostgreSQL/Redis pass, and transitions to `unhealthy` if the Discord Gateway disconnects or a dependency fails. With `restart: unless-stopped`, Docker updates the container status without killing the process; if you attach an external auto-restart watchdog (`autoheal`, Swarm, or Kubernetes `livenessProbe`), probe `/alive` for process liveness instead of `/health`. If you override the HTTP port via `ASPNETCORE_HTTP_PORTS`, override `healthcheck` in `docker-compose.yml` to match.
- **HTTP-only internal serving (no HTTPS redirection).**
  `Program.cs` does not call `UseHttpsRedirection()` or `UseHsts()`, so internal probes and endpoints serve plain HTTP directly without redirect warnings. If you expose any HTTP endpoints beyond the host, terminate TLS and enforce HSTS at a reverse proxy.

---

## 6. Upgrading to a New Release

1. Review [`CHANGELOG.md`](https://github.com/pk9r/gitcg-netcord/blob/main/CHANGELOG.md) and the GitHub Release notes for breaking changes or configuration updates.
2. **On the Database Server**, back up PostgreSQL and apply any new SQL migrations from the matching release tag/commit (see [Database & Redis Setup](Database-and-Redis-Setup#4-database-schema-migrations)).
3. **On the Bot Server**, pull the target image tag (e.g., `release-v2.1.0` or `latest`) and recreate the container:
   ```bash
   docker compose pull bot
   docker compose up -d bot
   ```
