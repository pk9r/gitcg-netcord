# Design

## Context

See `proposal.md` for motivation and file inventory. Currently, the repository configures parts of its Agent-Computer Interface (ACI) across `.mcp.json`, `.vscode/mcp.json`, `.claude/settings.json`, `.agents/skills/`, `scripts/optimize-agent-skills.ps1`, `openspec/config.yaml`, and a short section in `README.md`. However, these configurations assume developer-side prerequisites (CLI tools on `PATH`, user-local MCP registrations for `context7` and `dbx`, and Antigravity plugin budget tuning) that are not documented in one place. Meanwhile, `docs/wiki/` is reserved for the bilingual Discord player wiki (and operator deployment guides) synced to GitHub Wiki via `.github/workflows/sync-wiki.yml`.

## Goals / Non-Goals

**Goals:**
- Provide a single, deterministic English contributor guide (`docs/aci-setup.md`) covering environment tools, MCP server wiring across clients, skill budget management, and operational guardrails.
- Provide a concise, tool-agnostic root instruction file (`AGENTS.md`) so any coding agent opening the repository immediately sees build/test commands, Aspire resource ownership rules, EF Core CLI migration constraints, and MCP usage boundaries—without duplicating `openspec/config.yaml`.
- Keep all machine-specific secrets, dynamic Aspire PostgreSQL ports, and user-global MCP preferences out of version-controlled JSON configs.

**Non-Goals:**
- Do not modify `.mcp.json`, `.vscode/mcp.json`, `.claude/settings.json`, `scripts/optimize-agent-skills.ps1`, or `openspec/config.yaml`.
- Do not add standalone environment-check scripts (verification uses an inline PowerShell snippet in `docs/aci-setup.md`).
- Do not place developer ACI documentation inside `docs/wiki/` (avoiding coupling with `.github/workflows/sync-wiki.yml`).
- Do not modify any `.NET` application code, Aspire AppHost wiring, EF Core models, or test projects.

## Decisions

### Decision 1: Place `docs/aci-setup.md` outside `docs/wiki/` and write in English
- **Choice**: Store the contributor ACI guide at `docs/aci-setup.md` in English, linked from the `AI Agent Environment & Skills Optimization` section of `README.md`.
- **Rationale**: `.github/workflows/sync-wiki.yml` mirrors everything in `docs/wiki/` to the public GitHub Wiki (`gitcg-netcord.wiki.git`), which serves Discord bot users and self-hosters. Repository-internal contributor tooling (`agy`, `openspec`, `dbx`, `dotnet-diag`) does not belong in the public user wiki. English matches `README.md`, `CHANGELOG.md`, and `openspec/config.yaml`.
- **Alternative Considered**: Adding a page under `docs/wiki/` or expanding `README.md` inline. *Rejected*: `docs/wiki/` leaks internal agent-workflow details to end-user documentation, while putting full MCP/client setup inside `README.md` bloats the main landing page.

### Decision 2: Add a concise root `AGENTS.md` pointing to `openspec/config.yaml` and `docs/aci-setup.md`
- **Choice**: Create `AGENTS.md` at repository root containing only high-signal operational invariants: solution/project layout (`GitcgNetCord.slnx`, `src/AppHost`, `src/GitcgNetCord.MainApp`, `tests/GitcgNetCord.MainApp.Tests`, `tests/GitcgSkia.Tests`), scoped test commands, Aspire resource lifecycle (`aspire resource main stop/start`, never `aspire start/stop`), EF Core CLI-only migration rule (`dotnet ef ... --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`), SkiaSharp disposal reminder, and MCP tool roles (`aspire`, `context7`, `dbx`).
- **Rationale**: Non-OpenSpec sessions and non-Antigravity agents (Claude Code, Codex, VS Code Copilot) look for `AGENTS.md` at the repo root. Keeping it short avoids context bloat while referencing `openspec/config.yaml` and `docs/aci-setup.md` as authoritative details.
- **Alternative Considered**: Relying solely on `openspec/config.yaml` or creating multiple client-specific files (`CLAUDE.md`, `.cursorrules`, `.github/copilot-instructions.md`). *Rejected*: `openspec/config.yaml` is only injected during OpenSpec workflows, and maintaining multiple parallel instruction files risks drift; `AGENTS.md` is the cross-client convention.

### Decision 3: Three-tier environment tooling scope with inline PowerShell check
- **Choice**: Categorize prerequisites in `docs/aci-setup.md` into three explicit tiers:
  1. *Required Project Baseline*: `git`, `.NET 11 SDK` (`11.0.x`), `dotnet-ef`, `aspire` CLI, Docker/Podman, and `pwsh` (PowerShell 7+, needed for `scripts/optimize-agent-skills.ps1` and consistent cross-platform/UTF-8 shell behavior on Windows).
  2. *Agent & MCP Runtime*: `openspec` CLI, `Node.js` (`npm`/`npx`), `Python 3` (with `uv`/`uvx`), plus client-specific CLIs (`agy`, `claude`).
  3. *Recommended ACI Accelerators*: `rg` (`ripgrep`), `gh` (GitHub CLI), `jq`, and `.NET` diagnostics (`dotnet-trace`, `dotnet-dump`).
  Include a copy-paste PowerShell readiness snippet right inside `docs/aci-setup.md` checking `Get-Command` across tiers.
- **Rationale**: Separates hard build/run dependencies from agent-efficiency multipliers (e.g., `rg` and `jq` dramatically cut token waste on Windows where `rg` is not installed by default) while avoiding extra maintenance of another `.ps1` script.
- **Alternative Considered**: Creating `scripts/check-aci-env.ps1`. *Rejected*: Adds script surface area for a simple `Get-Command` check that users run once during machine setup.

### Decision 4: Keep `.mcp.json` / `.vscode/mcp.json` scoped to `aspire`; document `context7` and `dbx` as user-local MCP setup
- **Choice**: Leave `.mcp.json` and `.vscode/mcp.json` unchanged (defining only `aspire` via `aspire agent mcp`). Document in `docs/aci-setup.md` how contributors configure `context7` (`@upstash/context7-mcp` via `npx`) and `dbx` (PostgreSQL MCP) in their local/global client config, including how to obtain the local PostgreSQL connection string from the running Aspire AppHost (`src/AppHost/AppHost.cs` provisions database `gitcgnetcord` on resource `postgresql` with default password parameter `PGPASSWORD` unless overridden or using `UseRemotePostgres`).
- **Rationale**: Committing `context7` to `.mcp.json` risks duplicate server registrations for developers who already enable `context7` globally, and `dbx` requires machine-specific PostgreSQL endpoints/credentials (dynamic Aspire host port or remote DB credentials) that must never be committed.
- **Alternative Considered**: Adding `context7` and a placeholder `dbx` entry to `.mcp.json`. *Rejected*: Causes duplicate tool namespaces or broken startup when local PostgreSQL ports/credentials differ across machines.

## Risks / Trade-offs

- **[Risk] Rule drift between `AGENTS.md`, `docs/aci-setup.md`, and `openspec/config.yaml`**: Duplicating detailed instructions across three files can go stale when stack versions or workflows evolve.
  - **Mitigation**: Keep `AGENTS.md` strictly to concise invariants and link to `openspec/config.yaml` and `docs/aci-setup.md` for detailed procedures; avoid repeating package version numbers unnecessarily outside `Directory.Packages.props` / `openspec/config.yaml`.
- **[Risk] Aspire dynamic PostgreSQL port invalidating static `dbx` config**: When Aspire restarts the local `postgresql` container without a fixed host port, a static `dbx` connection string can fail to connect.
  - **Mitigation**: Document in `docs/aci-setup.md` how to inspect the active endpoint via Aspire Dashboard or `aspire describe`, and note the remote PostgreSQL option (`AppBuilderOptions:UseRemotePostgres`) for stable endpoints.
- **[Risk] Windows PowerShell 5.1 vs `pwsh` confusion**: Agents on Windows may run in PowerShell 5.1 if `pwsh` is missing or not invoked explicitly.
  - **Mitigation**: Highlight `pwsh` (PowerShell 7+) in Tier 1 and document PowerShell 5.1 syntax caveats (no `&&` chaining) in `AGENTS.md`.
