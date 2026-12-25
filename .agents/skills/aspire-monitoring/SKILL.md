---
name: aspire-monitoring
description: >-
  Inspect Aspire 17.0.1 runtime state, console logs, structured OpenTelemetry logs,
  distributed traces, and endpoints for `gitcg-netcord` (`main`, `match-tracker`,
  `internal-api`, `redis`, `postgresql`). Prefer Aspire MCP observability tools first,
  then `aspire` CLI (`describe`, `logs`, `otel`, `export`, `dashboard run`). Use `docker
  compose` logs instead when inspecting the WSL2/Docker `docker-compose.e2e.yml` stack.
license: MIT
metadata:
  author: gitcg-netcord
  version: "2.0.0"
---

# Aspire Monitoring (`gitcg-netcord`)

Use this skill to inspect health, endpoints, logs, and distributed traces on a locally running Aspire AppHost (`src/AppHost/AppHost.csproj`).

## Where To Look

| Target Environment | Primary Tool | Secondary Tool |
|---|---|---|
| Local Aspire AppHost (`aspire run` / `aspire start`) | **Aspire MCP** (`list_resources`, `list_structured_logs`, `list_traces`, `list_trace_structured_logs`, `list_console_logs`) | `aspire describe --format Json`, `aspire otel ...`, `aspire logs`, `aspire export` |
| Local E2E / Staging Compose (`docker-compose.e2e.yml`) | `docker compose -f docker-compose.e2e.yml ps -a` | `docker compose -f docker-compose.e2e.yml logs <service>` |

> Aspire CLI talks only to local backchannels (`~/.aspire/backchannels/`) unless querying a reachable dashboard via `--dashboard-url`.

## Investigation Workflow

1. **Check state & endpoints**:
   - MCP: `list_apphosts` -> (if needed `select_apphost`) -> `list_resources`.
   - CLI: `aspire describe --format Json` (add `--include-hidden` if helper containers/proxies are missing, or `--apphost src/AppHost/` if multiple AppHosts exist).
2. **Check distributed traces & structured logs first**:
   - MCP: `list_traces` (filter by `resourceName` or `search`) -> `list_trace_structured_logs` (`traceId`) for correlated spans/logs, or `list_structured_logs` (`resourceName`, `search`).
   - CLI:
     - `aspire otel traces [resource] --format Json`
     - `aspire otel spans [resource] --format Json`
     - `aspire otel logs [resource] --format Json` (supports `--trace-id <id>` and `--search "<text>"`)
3. **Inspect raw console output when startup/crash details aren't in OTel**:
   - MCP: `list_console_logs` (`resourceName`: `main`, `match-tracker`, `internal-api`, `redis`, `postgresql`, plus `search`).
   - CLI: `aspire logs <resource>` (or `--follow` interactively).
4. **Export shareable telemetry**:
   - CLI: `aspire export [resource]` writes `aspire-export-<timestamp>.zip` (`resources/`, `consolelogs/`, `structuredlogs/`, `traces/`).

## Standalone Dashboard

If inspecting OTLP telemetry without running the AppHost:
- Run `aspire dashboard run` as a background/daemon task (`IsDaemon: true`) because it blocks until stopped.
- Query it via `aspire otel logs --dashboard-url "<url-from-output>"` or `aspire otel traces --dashboard-url "<url>"`.

## Repo Notes

- `gitcg-netcord` services use `ServiceDefaults` (`src/ServiceDefaults/Extensions.cs`), exposing `/health` and `/alive` and exporting OpenTelemetry logs/traces/metrics to the Aspire dashboard.
- `aspire start --isolated` may randomize telemetry setup; prefer standard `aspire start` or developer `aspire run` when deep OTLP inspection is needed.
- Never print secret values from environment/dashboard output when summarizing findings.
