# Agent-Computer Interface (ACI) Setup Guide

This guide explains how to configure a contributor workstation and AI coding agent environment for **`gitcg-netcord`** (Antigravity, Claude Code, VS Code Copilot, or other MCP/skill-aware clients).

> **Scope note:** This document covers developer and AI agent tooling inside the repository. End-user Discord bot guides and operator self-hosting documentation live separately in [`docs/wiki/`](wiki/Home.md), which is automatically published to the public GitHub Wiki.

---

## 1. Environment Tooling Baseline

Install the required tools on your `PATH` so both contributors and shell-based agents run deterministic commands without fallback errors or excessive output parsing.

### Tier 1 — Required Project Baseline

| Tool | Purpose in `gitcg-netcord` | Notes |
| :--- | :--- | :--- |
| `git` | Source control, branching, release tags | Standard Git CLI |
| `.NET 11 SDK` (`11.0.x`) | Build, test, and `dotnet user-secrets` for `GitcgNetCord.slnx` | Targets `net11.0` |
| `dotnet-ef` | EF Core CLI migrations (`migrations add`, `database update`) | Required; startup never runs `Database.Migrate()` |
| `aspire` CLI | Local AppHost orchestration, logs, OTel, and `aspire agent mcp` | Matches Aspire `17.0.1` in `src/AppHost/AppHost.csproj` |
| Docker / Podman | Local container runtime for PostgreSQL (Aspire default `postgres:18.3`) and Redis | Required unless using remote DB/Redis |
| `pwsh` (PowerShell 7+) | Runs `scripts/optimize-agent-skills.ps1` and avoids Windows PS 5.1 quirks | Supports `&&` and consistent UTF-8 output |

### Tier 2 — Agent & MCP Runtime

| Tool | Purpose | Notes |
| :--- | :--- | :--- |
| `openspec` CLI | Spec-driven workflow (`list`, `status`, `instructions`, `validate`, `archive`) | Uses `openspec/config.yaml` |
| `Node.js` (`node`, `npm`, `npx`) | Runtime for `openspec` and `npx`-based stdio MCP servers (such as `context7`) | LTS recommended |
| `Python 3` (with `uv`/`uvx`) | Workflow scripting, JSON/YAML parsing, and Python-based MCP servers | Recommended via `uv` for isolated tool runs |
| Client CLI (`agy` / `claude`) | Managing Antigravity plugins (`agy plugin ...`) or Claude Code sessions | Install the CLI for your active AI client |

### Tier 3 — Recommended ACI Accelerators

| Tool | Why It Helps Agents |
| :--- | :--- |
| `rg` (`ripgrep`) | Fast code/symbol search; avoids slow PowerShell/shell fallbacks and cuts token usage |
| `gh` (GitHub CLI) | Inspects PRs, CI runs, and releases directly from the terminal |
| `jq` | Filters structured output from `openspec ... --json`, `aspire`, and `gh` without loading huge payloads |
| `dotnet-trace` / `dotnet-dump` | Diagnostics for SkiaSharp rendering hot paths and memory investigations (`dotnet-diag` skills) |

### Quick Verification Snippet

Run this read-only check in `pwsh` (or Windows PowerShell 5.1) to verify which tools are currently available on `PATH`:

```powershell
$tiers = [ordered]@{
    'Tier 1 (Required Project)' = @('git', 'dotnet', 'aspire', 'docker', 'pwsh')
    'Tier 2 (Agent & MCP)'      = @('openspec', 'node', 'npx', 'python', 'uv', 'agy', 'claude')
    'Tier 3 (ACI Accelerators)' = @('rg', 'gh', 'jq', 'dotnet-trace', 'dotnet-dump')
}

foreach ($tier in $tiers.GetEnumerator()) {
    Write-Host "`n=== $($tier.Key) ===" -ForegroundColor Cyan
    foreach ($cmd in $tier.Value) {
        $found = Get-Command $cmd -ErrorAction SilentlyContinue
        if ($found) {
            Write-Host ("  [OK]      {0,-14} {1}" -f $cmd, $found.Source) -ForegroundColor Green
        } else {
            Write-Host ("  [MISSING] {0,-14}" -f $cmd) -ForegroundColor Yellow
        }
    }
}

Write-Host "`n=== .NET EF Tool Check ===" -ForegroundColor Cyan
if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    dotnet ef --version
} else {
    Write-Host "  [MISSING] dotnet SDK not found on PATH" -ForegroundColor Yellow
}
```

*(If you use Podman instead of Docker, check `podman` in place of `docker`.)*

---

## 2. MCP Server Configuration

The repository intentionally commits only the `aspire` MCP server at workspace scope, while keeping documentation and database inspection servers (`context7`, `dbx`) in user-local client configuration.

| MCP Server | Scope | Why This Scope |
| :--- | :--- | :--- |
| `aspire` (`aspire agent mcp`) | **Repo-committed** ([`.mcp.json`](../.mcp.json), [`.vscode/mcp.json`](../.vscode/mcp.json)) | Zero secrets; works identically for every contributor |
| `context7` | **User-local / global** | Avoids duplicate server registrations if already configured globally |
| `dbx` (PostgreSQL MCP) | **User-local / global** | Depends on machine-specific Aspire dynamic ports or remote DB credentials |

### `aspire` (Pre-configured in Repo)

Both [`.mcp.json`](../.mcp.json) (Claude Code / compatible clients) and [`.vscode/mcp.json`](../.vscode/mcp.json) (VS Code) declare:

```json
{
  "mcpServers": {
    "aspire": {
      "command": "aspire",
      "args": ["agent", "mcp"]
    }
  }
}
```

For Antigravity or clients that do not auto-load `.mcp.json`, register the same `aspire agent mcp` stdio command in your global MCP settings.

### `context7` (User-Local Setup)

Used alongside [`.agents/skills/context7-mcp/SKILL.md`](../.agents/skills/context7-mcp/SKILL.md) to fetch current documentation for `.NET 11`, `NetCord` (`1.0.0-beta.29`), `.NET Aspire 17.0.1`, `SkiaSharp`, `EF Core 11`, and `VaultSharp`.

Add to your user-local MCP configuration (for example, Antigravity MCP settings or Claude user config):

```json
{
  "mcpServers": {
    "context7": {
      "command": "npx",
      "args": ["-y", "@upstash/context7-mcp"]
    }
  }
}
```

*(Optionally pass `--api-key <key>` or `CONTEXT7_API_KEY` if you have a higher-rate-limit key.)*

### `dbx` (User-Local PostgreSQL Inspection)

[`openspec/config.yaml`](../openspec/config.yaml) directs agents to inspect schema and `__EFMigrationsHistory` via `dbx` (`dbx_list_tables`, `dbx_describe_table`, `dbx_execute_query`) instead of guessing models or running ad-hoc `psql` scripts.

In [`src/AppHost/AppHost.cs`](../src/AppHost/AppHost.cs), Aspire configures local PostgreSQL as follows:
- **Resource name**: `postgresql` (Aspire default `postgres:18.3`)
- **Database resource / name**: `gitcgnetcorddb` / `gitcgnetcord`
- **Default username**: `postgres`
- **Default password parameter**: `postgresql-password` (defaults to `PGPASSWORD` unless overridden in user secrets/parameters)
- **Host port**: Dynamically assigned by Aspire unless using a remote connection string

To point your local `dbx` MCP server at the database:

1. Start the AppHost (`aspire run`), then check the live PostgreSQL host/port via the Aspire Dashboard or:
   ```powershell
   aspire describe
   ```
2. Build the PostgreSQL connection string (`Host=localhost;Port=<aspire-port>;Database=gitcgnetcord;Username=postgres;Password=PGPASSWORD`) and configure it in your user-local `dbx` MCP settings (never commit credentials or dynamic ports to `.mcp.json`).
3. **Stable endpoint alternative**: If you prefer a fixed connection string across restarts, set `AppBuilderOptions:UseRemotePostgres` to `true` with `ConnectionStrings:gitcgnetcorddb` configured in user secrets/environment for `src/AppHost`.

---

## 3. Skills & Context Budget Management

### Workspace & Plugin Layers

- **Workspace Skills (`.agents/skills/`)**: 9 repository-scoped skills committed in git:
  - **Aspire**: `aspire-orchestration`, `aspire-monitoring`
  - **OpenSpec**: `openspec-explore`, `openspec-propose`, `openspec-apply-change`, `openspec-update-change`, `openspec-sync-specs`, `openspec-archive-change`
  - **Docs lookup**: `context7-mcp`
- **Claude Code Plugin Marketplace ([`.claude/settings.json`](../.claude/settings.json))**: Enables `aspire@aspire-skills` from `microsoft/aspire-skills`.
- **Antigravity Global Plugins (`dotnet/skills`)**: Managed per workstation via [`scripts/optimize-agent-skills.ps1`](../scripts/optimize-agent-skills.ps1).

### Avoiding Context Truncation

Antigravity enforces an active skill budget (~68–70 total active skills across plugins, workspace `.agents/skills/`, user-global `~/.agents/skills/`, and built-ins before excluding skills from prompt context). Keeping heavy build/diagnostic plugins (`dotnet-msbuild` + `dotnet-diag`) always enabled alongside workspace and global skills exceeds that budget.

Use [`scripts/optimize-agent-skills.ps1`](../scripts/optimize-agent-skills.ps1) to apply the repository's zero-truncation profile, which keeps **6 core plugins (45 plugin skills)** active (`~63` total including `9` workspace skills, user-global skills, and built-ins) and disables **12 auxiliary / on-demand plugins**:

- **Active Core Profile (6 plugins / 45 skills)**:
  - `dotnet` (5), `dotnet11` (2), `dotnet-data` (2), `dotnet-test` (24), `dotnet-blazor` (10), `dotnet-aspnetcore` (2)
- **Disabled Auxiliary & On-Demand Plugins (12 plugins)**:
  - `azure`, `dotnet-maui`, `dotnet-winforms`, `dotnet-template-engine`, `dotnet-nuget`, `dotnet-test-migration`, `dotnet-upgrade`, `dotnet-advanced`, `dotnet-ai`, `dotnet-experimental`, `dotnet-msbuild` (21 — enable on-demand for binlog/MSBuild diagnostics), `dotnet-diag` (7 — enable on-demand for profiling/dumps)

```powershell
# Inspect current plugin status plus workspace/global skill totals
pwsh scripts/optimize-agent-skills.ps1 -Status

# Apply the clean zero-truncation profile (45 plugin skills, ~63 total)
pwsh scripts/optimize-agent-skills.ps1 -Apply

# Toggle heavy diagnostic plugins on-demand when investigating builds or performance
pwsh scripts/optimize-agent-skills.ps1 -EnableMsbuild
pwsh scripts/optimize-agent-skills.ps1 -DisableMsbuild
pwsh scripts/optimize-agent-skills.ps1 -EnableDiag
pwsh scripts/optimize-agent-skills.ps1 -DisableDiag

# Re-enable all plugins when switching to another repository workload
pwsh scripts/optimize-agent-skills.ps1 -Restore
```

---

## 4. Operational Guardrails & Lifecycles

These rules in [`openspec/config.yaml`](../openspec/config.yaml) prevent common agent failures in this codebase:

1. **Aspire AppHost Lifecycle & File Locks (`aspire-orchestration`)**
   - **Why**: Building or testing while Aspire is running holds Windows file locks (`MSB3491` / `CS2012`) on `main`, `match-tracker`, or `internal-api` outputs.
   - **How**: Check `aspire` MCP or `aspire ps` first. If a developer-started AppHost (`aspire run`) is running, stop the affected project resources (`aspire resource <name> stop`) across edits/tests and restart them afterward (`aspire resource <name> start`). When no AppHost is running, agents may run `aspire start --isolated --non-interactive` for verification and clean up with `aspire stop --non-interactive`.

2. **EF Core CLI-Only Migrations**
   - **Why**: Application startup intentionally never executes `Database.Migrate()`, `Database.EnsureCreated()`, or runtime DDL.
   - **How**: All schema changes must use explicit `--project` and `--startup-project` flags:
     ```powershell
     dotnet ef migrations add <MigrationName> --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp
     dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp
     ```

3. **Scoped Testing**
   - Prefer targeting the affected xUnit test project (`tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` or `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`) rather than running full-solution builds/tests on every iteration.

4. **Graphics & UI Invariants**
   - Dispose all SkiaSharp native resources (`SKBitmap`, `SKCanvas`, `SKImage`, `SKPaint`).
   - Keep all user-facing Discord command names, descriptions, embeds, and error notices in English.
