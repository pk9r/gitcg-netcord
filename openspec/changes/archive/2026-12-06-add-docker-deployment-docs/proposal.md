# Proposal

## Why

The project wiki currently lists the self-hosting guide as planned (`*(planned)*` / `*(dự kiến)*`), and `README.md` only covers local development via `.NET Aspire`. Operators who want to deploy `gitcg-netcord` using the published `ghcr.io/pk9r/gitcg-netcord` Docker image—especially when running the bot server separately from the PostgreSQL/Redis server—lack clear, modular instructions covering database/cache preparation, network/TLS security, OpenBao secret bootstrapping, manual SQL migrations, and production operational caveats.

## What Changes

- Split the English-only self-hosting documentation under `docs/wiki/` into two focused guides assuming a **separate Bot Server + Database/Redis Server** topology:
  1. `docs/wiki/Database-and-Redis-Setup.md`: Dedicated prerequisite guide for preparing **PostgreSQL 17.x** and **Redis** (`HybridCache`) on a separate database host:
     - Provisioning PostgreSQL (`17.6` / `17.x`, `gitcgnetcord` database, dedicated least-privilege role) and Redis (`7-alpine`, AOF persistence, password/ACL auth).
     - Network, firewall, and transport security (private network/VPC/VPN, restricting `5432`/`6379` to the bot server IP, `listen_addresses`/`pg_hba.conf`, and SSL/TLS).
     - Connection string formats for `ConnectionStrings__gitcgnetcorddb` (Npgsql) and `ConnectionStrings__redis` (StackExchange.Redis).
     - Manual schema migration procedure recommending an idempotent SQL script (`dotnet ef migrations script --idempotent` reviewed and applied via `psql`, with `dotnet ef database update` as a secondary alternative), explaining that startup never runs `Database.Migrate()` and the runtime image does not include the .NET SDK or `dotnet-ef`.
     - PostgreSQL backup and restore commands (`pg_dump` / `psql`).
  2. `docs/wiki/Self-Hosting-and-Deployment.md`: Focused Docker deployment guide for the **Bot Server** running `ghcr.io/pk9r/gitcg-netcord`:
     - Discord Developer Portal prerequisites (`Discord:Token` and Privileged Gateway Intents required by `GatewayIntents.All`).
     - Docker image metadata (`ghcr.io/pk9r/gitcg-netcord:latest` / `release-v<version>`, `linux/amd64`, non-root `$APP_UID`, ports `8080`/`8081`).
     - Bot environment variables and optional OpenBao KV v2 configuration (AppRole and static token auth, 5-second timeout, fail-fast behavior), omitting incomplete AI features (`OpenAiOptions`, `DuelAssistantOptions`) and unused obsolete options (`CardCodeModuleOptions`).
     - Embedded example `docker-compose.yml` for the Bot Server (`bot` service connecting to the separate PostgreSQL/Redis host) and startup sequence referencing `Database-and-Redis-Setup`.
     - Operational and security notes: do not expose port `8080`/`8081` publicly (as `/api/reports/daily/trigger` has no authentication), and note that `/health` and `/alive` endpoints are only mapped in `Development`.
     - Release upgrade steps linking back to `Database-and-Redis-Setup` for pre-upgrade backups and SQL migrations.
- Update `docs/wiki/Home.md`, `docs/wiki/Home-vi.md` (noted as `(English)`), `docs/wiki/_Sidebar.md`, and `README.md` to link to both guides and replace the planned placeholder.
- Leave all application code, Dockerfiles, compose files, and CI workflows unchanged.

## Capabilities

### New Capabilities
- *(none — pure documentation change; `skip_specs: true` in `.openspec.yaml`)*

### Modified Capabilities
- *(none)*

## Impact

- **Files affected**: `docs/wiki/Database-and-Redis-Setup.md` (new), `docs/wiki/Self-Hosting-and-Deployment.md`, `docs/wiki/Home.md`, `docs/wiki/Home-vi.md`, `docs/wiki/_Sidebar.md`, and `README.md`.
- **Infrastructure**: No new infrastructure requirements; documents existing PostgreSQL 17.6, Redis, and optional OpenBao KV v2 dependencies across a split Bot/Database server topology.
- **Automation**: Changes under `docs/wiki/**` automatically sync to the GitHub Wiki on push to `main` via `.github/workflows/sync-wiki.yml`.
