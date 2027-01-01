> 🌐 **English**

# Database & Redis Setup (Separate Host)

**gitcg-netcord** requires **PostgreSQL** (`18+`) for persistent data storage and **Redis** for distributed caching (`HybridCache`) and match-tracking event streaming. Because the application is designed to work cleanly when the **Database/Cache Server is separate from the Bot Server**, this guide walks through provisioning, securing, and migrating PostgreSQL and Redis on a dedicated host before deploying the bot container.

> Once PostgreSQL and Redis are ready and migrated, continue to [Self-Hosting & Deployment](Self-Hosting-and-Deployment) to start the bot container on your Bot Server.

---

## 1. Topology & Network Security

```text
+--------------------------------------+      Private Network / TLS      +---------------------------------------+
|              BOT SERVER              | ------------------------------> |       DATABASE & CACHE SERVER         |
|                                      |   TCP 5432 (PostgreSQL)         |                                       |
|  - ghcr.io/pk9r/gitcg-netcord        |   TCP 6379 (Redis)              |  - PostgreSQL 18.7 ("gitcgnetcord")   |
|  - Connects outbound to DB & Redis   |                                 |  - Redis 8 (HybridCache)              |
+--------------------------------------+                                 +---------------------------------------+
```

Follow these security baselines when PostgreSQL and Redis live on a separate host:

- **Never expose PostgreSQL (`5432`) or Redis (`6379`) to the public internet.**
- Connect the Bot Server and Database Server over a **private network / VPC / WireGuard / Tailscale** tunnel.
- Restrict firewall rules on the Database Server so inbound `5432/tcp` and `6379/tcp` are allowed **only from the Bot Server's IP address**.
- Enforce strong authentication (`scram-sha-256` for PostgreSQL; `requirepass` or ACLs for Redis) and **enable TLS** if traffic crosses any untrusted network segment.

---

## 2. Provisioning PostgreSQL & Redis

### Option A: Docker Compose on the Database Server

Create a `docker-compose.yml` on your **Database Server**. Bind ports `5432` and `6379` strictly to the server's private/VPN interface IP (`<db-private-ip>`), not `0.0.0.0`:

```yaml
services:
  postgres:
    image: postgres:18.7
    restart: unless-stopped
    environment:
      POSTGRES_USER: gitcgnetcord
      POSTGRES_PASSWORD: change-me-strong-pg-password
      POSTGRES_DB: gitcgnetcord
    ports:
      - "<db-private-ip>:5432:5432"
    volumes:
      - postgres_data:/var/lib/postgresql
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U gitcgnetcord -d gitcgnetcord"]
      interval: 10s
      timeout: 5s
      retries: 5

  redis:
    image: redis:8-alpine
    restart: unless-stopped
    command:
      - "redis-server"
      - "--appendonly"
      - "yes"
      - "--requirepass"
      - "change-me-strong-redis-password"
    ports:
      - "<db-private-ip>:6379:6379"
    volumes:
      - redis_data:/data
    healthcheck:
      test: ["CMD", "redis-cli", "-a", "change-me-strong-redis-password", "ping"]
      interval: 10s
      timeout: 5s
      retries: 5

volumes:
  postgres_data:
  redis_data:
```

Start the data services on the Database Server:

```bash
docker compose up -d
```

### Option B: Native or Managed PostgreSQL & Redis

If you use native OS packages or a managed database service:

1. **PostgreSQL (`18+`)**:
   - Create a dedicated database (`gitcgnetcord`) and role (e.g., `gitcgnetcord`) owning that database.
   - Set `listen_addresses` in `postgresql.conf` to the private interface IP (or `'*'` if gated by firewall) and add a rule in `pg_hba.conf` scoped to the Bot Server IP:
     ```text
     hostssl gitcgnetcord    gitcgnetcord    <bot-server-ip>/32    scram-sha-256
     ```
     *(Use `host` instead of `hostssl` only when communicating exclusively over an encrypted private tunnel without PostgreSQL TLS.)*
2. **Redis (`512 MiB–1 GiB` RAM recommended)**:
   - Bind Redis to the private interface IP, set a strong `requirepass` (or ACL user), and enable persistence (`appendonly yes`).
   - Starting in `v4.1.0`, deck image scanner warmup caches 642+ raw HoYoLAB card artworks and the serialized fingerprint index (~2.6 MiB) in Redis (1-day TTL), using roughly **`370–380 MiB`** of Redis memory. Allocate at least **`512 MiB–1 GiB`** RAM (and size `maxmemory` / AOF disk accordingly).
   - Enable TLS (`tls-port`) if Redis traffic traverses a non-encrypted network.

---

## 3. Connection String Formats (for the Bot Server)

The Bot Server reads these two ASP.NET Core connection string keys (via environment variables or OpenBao):

| Configuration Key | OpenBao / JSON Key | Purpose |
| :--- | :--- | :--- |
| `ConnectionStrings__gitcgnetcorddb` | `ConnectionStrings:gitcgnetcorddb` | Primary PostgreSQL database (`AppDbContext` / Npgsql) |
| `ConnectionStrings__redis` | `ConnectionStrings:redis` | Distributed cache (`HybridCache` via StackExchange.Redis) |

### Example Connection Strings

- **PostgreSQL (with TLS required — recommended across hosts):**
  ```text
  Host=<db-server-ip>;Port=5432;Database=gitcgnetcord;Username=gitcgnetcord;Password=<pg-password>;Ssl Mode=Require
  ```
- **PostgreSQL (over an already-encrypted private tunnel without DB TLS):**
  ```text
  Host=<db-server-ip>;Port=5432;Database=gitcgnetcord;Username=gitcgnetcord;Password=<pg-password>
  ```
- **Redis (private network, password auth):**
  ```text
  <db-server-ip>:6379,password=<redis-password>,abortConnect=false
  ```
- **Redis (with TLS enabled):**
  ```text
  <db-server-ip>:6379,password=<redis-password>,ssl=true,abortConnect=false
  ```

---

## 4. Database Schema Migrations

**Application startup never executes `Database.Migrate()` or `EnsureCreated()`.** You must apply the database schema before starting the bot container for the first time, and whenever a new release adds EF Core migrations.

Because `ghcr.io/pk9r/gitcg-netcord` is a runtime-only image (`mcr.microsoft.com/dotnet/aspnet:11.0-alpine`) without the .NET SDK, repository source, or `dotnet-ef`, the **recommended production approach** is to generate an **idempotent SQL migration script** (`migrations.sql`), review the SQL statements, and apply it directly on the Database Server using `psql`—avoiding direct EF CLI network access to your production database.

### Recommended: Generate & Apply an Idempotent SQL Script

1. **Generate `migrations.sql`** on a workstation or CI runner that has the [.NET 11 SDK](https://dotnet.microsoft.com/download) (`11.0.x`), `dotnet-ef`, and a checkout of the matching release tag/commit:

   ```bash
   # Install EF Core CLI (once)
   dotnet tool install --global dotnet-ef

   # Generate an idempotent SQL script covering all migrations
   dotnet ef migrations script --idempotent \
     --project src/GitcgNetCord.MainApp \
     --startup-project src/GitcgNetCord.MainApp \
     -o migrations.sql
   ```

   *(For upgrades where you know your current migration name, you can generate an incremental script with `dotnet ef migrations script <FromMigration> <ToMigration> ...`, or keep `--idempotent` so migrations already recorded in `__EFMigrationsHistory` are safely skipped.)*

> **PostgreSQL 18+ Upgrade Note (`MigrateTrackedMatchesIdToUuidv7`):** The `TrackedMatches` UUIDv7 primary key migration uses PostgreSQL 18's native `uuidv7()` function (`DEFAULT uuidv7()` and in-place backfill of existing rows). If your existing server still runs PostgreSQL 17.x or earlier, upgrade your PostgreSQL instance to **18+** before applying this migration. Also note that `postgres:18+` Docker images use `/var/lib/postgresql` as the data volume mount path instead of `/var/lib/postgresql/data`.

2. **Copy `migrations.sql` to the Database Server** (for example with `scp`) and review it before execution.

3. **Apply `migrations.sql` with `psql`** on the Database Server:

   ```bash
   # If PostgreSQL runs in Docker Compose on the Database Server:
   docker compose exec -T postgres \
     psql -v ON_ERROR_STOP=1 -U gitcgnetcord -d gitcgnetcord < migrations.sql

   # Or if PostgreSQL is installed natively / using local psql on the Database Server:
   psql -v ON_ERROR_STOP=1 -U gitcgnetcord -d gitcgnetcord -f migrations.sql
   ```

4. **Optional post-backfill index maintenance (after `MigrateTrackedMatchesIdToUuidv7`):** To compact the `PK_TrackedMatches` B-tree and refresh planner statistics after rewriting historical primary keys, run:

   ```sql
   REINDEX INDEX CONCURRENTLY "PK_TrackedMatches";
   VACUUM ANALYZE "TrackedMatches";
   ```

<details>
<summary>Alternative: Apply migrations remotely with <code>dotnet ef database update</code></summary>

If you temporarily allow migration access from a trusted host with the .NET 11 SDK and repository checkout, you can run EF Core migrations directly against the remote Database Server:

```bash
dotnet ef database update \
  --project src/GitcgNetCord.MainApp \
  --startup-project src/GitcgNetCord.MainApp \
  -- "Host=<db-server-ip>;Port=5432;Database=gitcgnetcord;Username=gitcgnetcord;Password=<pg-password>;Ssl Mode=Require"
```

</details>

---

## 5. Backup & Restore

Before upgrading the bot to a new release, take a PostgreSQL backup on the Database Server:

```bash
# Backup (Docker Compose on the Database Server)
docker compose exec -T postgres \
  pg_dump -U gitcgnetcord gitcgnetcord > backup-$(date +%F).sql

# Restore (if rollback is required)
docker compose exec -T postgres \
  psql -v ON_ERROR_STOP=1 -U gitcgnetcord -d gitcgnetcord < backup-YYYY-MM-DD.sql
```

*(For native PostgreSQL, run `pg_dump -U gitcgnetcord gitcgnetcord > backup-$(date +%F).sql` and `psql -v ON_ERROR_STOP=1 -U gitcgnetcord -d gitcgnetcord -f backup-YYYY-MM-DD.sql` directly on the Database Server.)*

---

## Next Step

Once PostgreSQL is migrated and Redis is reachable from your Bot Server, proceed to [Self-Hosting & Deployment](Self-Hosting-and-Deployment) to configure Discord credentials, optional OpenBao secrets, and launch `ghcr.io/pk9r/gitcg-netcord`.
