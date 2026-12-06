# Proposal

## Why

The repository already relies on a tailored Agent-Computer Interface (ACI) stack—including `.mcp.json`, `.vscode/mcp.json`, `.claude/settings.json`, `.agents/skills/`, `scripts/optimize-agent-skills.ps1`, and operational rules in `openspec/config.yaml`—yet these pieces are scattered and lack a unified setup guide. Contributors and coding agents onboarding on a new machine have no single reference explaining required environment tools, user-local MCP setup (`context7` and `dbx` alongside repo-scoped `aspire`), skill context-budget management, or Aspire/EF Core operational guardrails.

## What Changes

- Add an English developer-facing ACI configuration guide at `docs/aci-setup.md` (kept separate from `docs/wiki/`, which is synced publicly for Discord bot end users via `.github/workflows/sync-wiki.yml`), covering:
  - **Environment Tooling Baseline** across three tiers:
    - *Required Project Baseline*: `git`, `.NET 11 SDK`, `dotnet-ef`, `aspire` CLI, Docker/Podman, and `pwsh` (PowerShell 7+).
    - *Agent & MCP Runtime*: `openspec` CLI, `Node.js` (`npm`/`npx`), `Python 3` (with `uv`/`uvx`), plus client-specific CLIs (`agy`, `claude`).
    - *Recommended ACI Accelerators*: `rg` (`ripgrep`), `gh` (GitHub CLI), `jq`, and `.NET` diagnostics (`dotnet-trace`, `dotnet-dump`).
    - An inline PowerShell verification snippet to validate `PATH` readiness without adding a separate script file.
  - **MCP Server Setup** across clients (Antigravity, Claude Code, VS Code): keeping `.mcp.json` and `.vscode/mcp.json` unchanged (with `aspire` only), while providing copy-paste user/local configuration guidance for `context7` and `dbx` (connecting to the local Aspire PostgreSQL database `gitcgnetcord` or a remote PostgreSQL instance without committing local ports or credentials).
  - **Skills & Context Budget Management**: explaining the 12 workspace skills in `.agents/skills/`, global plugins (`dotnet/skills`, `aspire@aspire-skills`), and Strategy B (Zero-Truncation: 6 core plugins / 61 active plugin skills) managed by `scripts/optimize-agent-skills.ps1` (`-Status`, `-Apply`, `-EnableBlazor`, `-DisableBlazor`, `-Restore`).
  - **Operational Guardrails & Lifecycles**: documenting *why* and *how* agents follow Aspire process ownership (`aspire resource main stop/start` during apply rather than `aspire start`/`aspire stop`), EF Core CLI-only migrations (`dotnet ef` with explicit `--project` and `--startup-project`), and scoped xUnit execution.
- Add a concise `AGENTS.md` at the repository root serving as an agent-facing entrypoint for any AI client (Antigravity, Claude Code, Codex, Copilot), summarizing build/test commands, Aspire resource lifecycle boundaries, EF Core migration rules, MCP tool preferences, and links to `docs/aci-setup.md` and `openspec/config.yaml`.
- Update `README.md` under `AI Agent Environment & Skills Optimization` to link to `docs/aci-setup.md` and `AGENTS.md`.
- Keep `.mcp.json`, `.vscode/mcp.json`, `.claude/settings.json`, `scripts/optimize-agent-skills.ps1`, `openspec/config.yaml`, `docs/wiki/`, and all `.NET` source/test projects unchanged.

## Capabilities

### New Capabilities
- *(none — pure documentation and agent-onboarding change; `skip_specs: true` in `.openspec.yaml`)*

### Modified Capabilities
- *(none)*

## Impact

- **Files affected**: `docs/aci-setup.md` (new), `AGENTS.md` (new), and `README.md` (updated link/summary).
- **Infrastructure Requirements**: None. No new databases, caches, secrets infrastructure, or Aspire AppHost resources are added; documents existing local Aspire (`postgresql`, `redis`, `main`), `aspire` MCP, and optional user-local `context7` / `dbx` MCP tooling.
- **Compatibility**: Non-breaking documentation addition; existing `.mcp.json`, `.vscode/mcp.json`, CI workflows, and runtime bot behavior remain untouched.
