# E2E & Staging Docker Compose Setup

This guide covers running the self-contained [`docker-compose.e2e.yml`](../docker-compose.e2e.yml) stack in **Dev** mode (no OpenBao required) and **Staging** mode (with OpenBao).

## Services Overview

`docker-compose.e2e.yml` orchestrates:

1. `postgres` (`postgres:17-alpine`) & `redis` (`redis:7-alpine`) with healthchecks
2. `db-migrate` ([`deploy/e2e/Dockerfile.migrator`](../deploy/e2e/Dockerfile.migrator)) running `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp --configuration Release --no-build`
3. `db-seed` running `dotnet GitcgNetCord.MainApp.dll --seed` when `DEV_SEED_ENABLED=true` (exits `0` as a no-op when `false`; strictly blocked in `Production`)
4. `main` (`GitcgNetCord.MainApp`), `match-tracker` (`GitcgNetCord.MatchTracker`), and `internal-api` (`GitcgNetCord.InternalApi`)
5. `haproxy` (`haproxy:3.1-alpine`) terminating TLS on `:8443` and HTTP on `:8080`, forwarding `X-Forwarded-For`, `X-Forwarded-Proto`, and `/_blazor` WebSockets for web auth (`/auth/hoyolab`), while blocking `/health`, `/alive`, `/api/`, and `/` with `403`

Only `haproxy` publishes host ports (`HAPROXY_HTTP_PORT`, `HAPROXY_HTTPS_PORT`); `postgres`, `redis`, `main`, `match-tracker`, and `internal-api` stay internal to the Docker bridge network.

## Prerequisites

1. Copy [`.env.e2e.example`](../.env.e2e.example) to `.env` (gitignored):

   **Linux / macOS:**
   ```bash
   cp .env.e2e.example .env
   ```

   **Windows (PowerShell):**
   ```powershell
   Copy-Item .env.e2e.example .env
   ```

2. **TLS certificate (`deploy/e2e/certs/localhost.pem`, gitignored):**
   - **Automatic (Linux & Windows):** If `deploy/e2e/certs/localhost.pem` does not exist when the stack starts, [`deploy/e2e/haproxy-entrypoint.sh`](../deploy/e2e/haproxy-entrypoint.sh) automatically generates a self-signed certificate inside the `haproxy` container.
   - **Optional pre-generation on Windows:**
     ```powershell
     pwsh ./scripts/generate-e2e-cert.ps1
     ```

---

## Mode A: Dev (No OpenBao Required)

Use `ASPNETCORE_ENVIRONMENT=Development` and leave all `OPENBAO_*` variables empty in `.env`:

### Option 1: Headless Dev (DB, Web `/auth/hoyolab`, HAProxy, APIs only)
```dotenv
ASPNETCORE_ENVIRONMENT=Development
Discord__Token=
Discord__AllowHeadlessInDevelopment=true
OPENBAO_ADDR=
DEV_SEED_ENABLED=true
HOYOLAB_MOCK_ENABLED=true
```
`MainApp`, `MatchTracker`, and `InternalApi` skip Discord Gateway/REST startup while keeping `/health`, `/auth/hoyolab`, `/_blazor`, PostgreSQL, Redis, and `InternalApi` active.

### Option 2: Full Discord Bot in Dev (Direct Token, No OpenBao)
```dotenv
ASPNETCORE_ENVIRONMENT=Development
Discord__Token=<your-dev-bot-token>
Discord__AllowHeadlessInDevelopment=false
OPENBAO_ADDR=
DEV_SEED_ENABLED=true
HOYOLAB_MOCK_ENABLED=true
```

Start the stack (no `.env` edit needed if testing defaults via `--env-file .env.e2e.example`):
```bash
docker compose -f docker-compose.e2e.yml up -d --build
```

---

## Mode B: Staging (With OpenBao)

Use `ASPNETCORE_ENVIRONMENT=Staging` and configure OpenBao credentials in `.env` (never commit `.env`):

```dotenv
ASPNETCORE_ENVIRONMENT=Staging
Discord__Token=
Discord__AllowHeadlessInDevelopment=false
OPENBAO_ADDR=https://your-openbao.example.com
OPENBAO_MOUNT=secret
OPENBAO_PATH=bot
OPENBAO_NAMESPACE=
OPENBAO_ROLE_ID=<approle-role-id>
OPENBAO_SECRET_ID=<approle-secret-id>
# Or OPENBAO_TOKEN=<token>

# Match the URL players/testers use to reach /auth/hoyolab on this staging host
HoyolabWebAuth__PublicBaseUrl=https://localhost:8443

DEV_SEED_ENABLED=true
DEV_SEED_DISCORD_USER_ID=
HOYOLAB_MOCK_ENABLED=true
```

> **Important:** Any OpenBao secret path used with `docker-compose.e2e.yml` MUST NOT define `ConnectionStrings:*`, so Compose's `postgres` and `redis` connection strings are preserved.

Start the stack on the staging server:
```bash
docker compose -f docker-compose.e2e.yml up -d --build
```

For clean Staging runs without synthetic data, set `DEV_SEED_ENABLED=false` and `HOYOLAB_MOCK_ENABLED=false`.

### Staging Verification Checklist
1. Confirm `db-migrate` and `db-seed` exited `0`, and `postgres`, `redis`, `main`, `match-tracker`, `internal-api`, and `haproxy` report `healthy`:
   ```bash
   docker compose -f docker-compose.e2e.yml ps -a
   ```
2. Confirm `main`, `match-tracker`, and `internal-api` resolved `Discord:Token` from OpenBao and connected cleanly:
   ```bash
   docker compose -f docker-compose.e2e.yml logs --tail=50 main match-tracker internal-api
   ```
3. Test Discord slash commands against the seeded mock account (set `DEV_SEED_DISCORD_USER_ID` to your Discord user ID if your account is not the bot application owner):
   - `/card`
   - `/tcg`
   - `/card-snapshot list`
   - `/tcg-track stats`
   - `/tcg-track history`
   - `/dashboard`

---

## Manual Seeding (`--seed`)

To run or re-run the idempotent non-Production seeder manually against a specific Discord user ID:

```bash
docker compose -f docker-compose.e2e.yml run --rm db-seed --seed --discord-user-id 123456789012345678
```

When `--discord-user-id` / `DEV_SEED_DISCORD_USER_ID` is omitted:
- If `Discord:Token` is configured (directly or via OpenBao), `--seed` resolves the bot application owner's Discord user ID via Discord REST.
- In offline `Development` without `Discord:Token`, `--seed` binds records to deterministic fallback ID `100000000000000001`.

## Verification Commands

- Validate compose configuration:
  ```bash
  docker compose -f docker-compose.e2e.yml --env-file .env.e2e.example config
  ```
- Verify HAProxy allowlist/denylist over HTTPS:
  ```bash
  curl -k -i https://localhost:8443/auth/hoyolab
  curl -k -i https://localhost:8443/health   # Expect 403 Forbidden
  curl -k -i https://localhost:8443/api/     # Expect 403 Forbidden
  ```
- Trigger daily snapshot & report check internally via `internal-api`:
  ```bash
  docker compose -f docker-compose.e2e.yml exec internal-api \
    curl -fsS -X POST "http://127.0.0.1:8080/api/reports/daily/trigger?forceUpdate=true"
  ```
