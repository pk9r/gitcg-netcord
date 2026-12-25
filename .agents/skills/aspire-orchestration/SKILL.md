---
name: aspire-orchestration
description: >-
  Manage Aspire 17.0.1 AppHost lifecycle and resource commands for gitcg-netcord (.NET 11).
  Use when starting/stopping/waiting on the AppHost (`src/AppHost/AppHost.csproj`),
  resolving file locks (`MSB3491`, `CS2012`), managing `main`, `match-tracker`, or
  `internal-api` resources, checking `aspire ps`/`describe`, or diagnosing setup with `doctor`.
  Prefer Aspire MCP tools first, then `aspire` CLI (`--non-interactive`). For container
  E2E/Staging (`docker-compose.e2e.yml`), use `docker compose` instead.
license: MIT
metadata:
  author: gitcg-netcord
  version: "2.0.0"
---

# Aspire Orchestration (`gitcg-netcord`)

Repo stack: **.NET 11 (`net11.0`)**, **Aspire `17.0.1`** (`src/AppHost/AppHost.csproj`).

## Project Resources (`src/AppHost/AppHost.cs`)

| Resource | Project / Backing Service | Health Check |
|---|---|---|
| `main` | `src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj` | `/health` |
| `match-tracker` | `src/GitcgNetCord.MatchTracker/GitcgNetCord.MatchTracker.csproj` | `/health` |
| `internal-api` | `src/GitcgNetCord.InternalApi/GitcgNetCord.InternalApi.csproj` | `/health` |
| `redis` | Aspire Redis container (unless `AppBuilderOptions:UseRemoteRedis=true`) | — |
| `postgresql` / `gitcgnetcorddb` | PostgreSQL 18.3 container + pgAdmin (unless `UseRemotePostgres=true`) | — |

## Tool Preference: MCP First, CLI Fallback

1. **Aspire MCP** (when connected): `list_apphosts`, `select_apphost`, `list_resources`, `wait_for_resources`, `execute_resource_command`, `doctor`, `search_docs`, `get_doc`.
2. **Aspire CLI (`17.0.1`)**: Always pass `--non-interactive` in agent runs and `--format Json` when parsing output (`ps`, `describe`, `start`, `integration list/search`). Never run `dotnet run` directly on `src/AppHost`.

## Lifecycle & File-Lock Rules (`MSB3491` / `CS2012`)

Agents may manage the AppHost (`aspire start`, `aspire start --isolated`, `aspire stop`) as needed, while respecting any AppHost the developer already started:

1. **Check before building or starting**: Run MCP `list_apphosts` / `list_resources` (or `aspire ps --format Json`).
2. **Developer session already running**:
   - Prefer stopping only affected resources before `dotnet build` / `dotnet test` so DB/Redis containers and the dashboard stay up:
     - MCP: `execute_resource_command` with `stop` / `start` on `main`, `match-tracker`, or `internal-api` (keep in mind `MainApp.Tests` builds `MainApp`, `MatchTracker`, `InternalApi`, and `Core`).
     - CLI: `aspire resource <name> stop --non-interactive`, then `aspire resource <name> start --non-interactive` (or `rebuild`).
   - Run `aspire stop --non-interactive` when editing `src/AppHost` itself or when resource-level stopping does not release a lock.
3. **No AppHost running (agent-owned verification)**:
   - Start with `aspire start --non-interactive` (or `aspire start --isolated --non-interactive` to avoid port/state collisions with other worktrees/instances).
   - Wait for readiness with MCP `wait_for_resources` or `aspire wait <resource> --non-interactive` (never manual `curl` retry loops).
   - Clean up agent-started instances with `aspire stop --non-interactive` when finished.

## Common Operations

| Goal | MCP Tool | CLI Equivalent |
|---|---|---|
| Check running AppHosts/resources | `list_apphosts` / `list_resources` | `aspire ps --format Json` |
| Include hidden proxies/helpers | — | `aspire ps --include-hidden --format Json` |
| Wait until healthy/up | `wait_for_resources` | `aspire wait <displayName> --non-interactive` |
| Stop/start/restart one service | `execute_resource_command` | `aspire resource <name> <stop\|start\|restart\|rebuild>` |
| Start/stop AppHost | — | `aspire start [--isolated] --non-interactive` / `aspire stop --non-interactive` |
| Diagnose SDK/Docker/cert issues | `doctor` | `aspire doctor --non-interactive` |
| Lookup Aspire 17 docs/integrations | `search_docs`, `get_doc`, `list_integrations` | `aspire docs search`, `aspire integration search <q> --format Json` |
| Container E2E / Staging stack | — | `docker compose -f docker-compose.e2e.yml ...` (outside Aspire) |
