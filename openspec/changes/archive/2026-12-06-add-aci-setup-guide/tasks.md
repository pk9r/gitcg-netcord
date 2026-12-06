# Tasks

## 1. Contributor ACI Setup Guide (`docs/aci-setup.md`)

- [x] 1.1 Create `docs/aci-setup.md` with the three-tier Environment Tooling Baseline (`Required Project Baseline`, `Agent & MCP Runtime`, `Recommended ACI Accelerators`) and an inline PowerShell `Get-Command` verification snippet; verify the snippet runs cleanly in `pwsh` without modifying repository files.
- [x] 1.2 Document MCP server configuration in `docs/aci-setup.md`: explain repo-scoped `aspire` (`.mcp.json` and `.vscode/mcp.json`) and provide user-local setup examples for `context7` and `dbx` (including inspecting the Aspire PostgreSQL `gitcgnetcord` endpoint via `aspire describe` / Aspire Dashboard and the `AppBuilderOptions:UseRemotePostgres` option); verify all referenced file paths and resource names match `src/AppHost/AppHost.cs`.
- [x] 1.3 Document workspace skills (`.agents/skills/`), global plugin profiles (`dotnet/skills`, `aspire@aspire-skills`), Strategy B Zero-Truncation via `scripts/optimize-agent-skills.ps1`, and operational guardrails (Aspire process ownership `aspire resource main stop/start`, `dotnet ef` CLI-only migrations, and scoped xUnit testing); verify all script flags match `scripts/optimize-agent-skills.ps1`.

## 2. Agent Entrypoint (`AGENTS.md`) and `README.md` Integration

- [x] 2.1 Create concise root `AGENTS.md` summarizing solution layout (`GitcgNetCord.slnx`), build/test commands, Aspire resource lifecycle boundaries, EF Core CLI migration commands (`--project` and `--startup-project`), SkiaSharp disposal expectations, Windows PowerShell syntax notes, and links to `docs/aci-setup.md` and `openspec/config.yaml`; verify all referenced paths exist in the repository.
- [x] 2.2 Update the `AI Agent Environment & Skills Optimization` section in `README.md` to link to `docs/aci-setup.md` and `AGENTS.md` while keeping existing `scripts/optimize-agent-skills.ps1` examples intact; verify relative links resolve cleanly.

## 3. Validation & Verification

- [x] 3.1 Confirm `.mcp.json`, `.vscode/mcp.json`, `.claude/settings.json`, `scripts/optimize-agent-skills.ps1`, `openspec/config.yaml`, and `docs/wiki/` remain unmodified via `git status --short`, and validate the OpenSpec change with `openspec validate add-aci-setup-guide --strict`.
- [x] 3.2 Run scoped xUnit tests (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` and `dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`) per repository task policy to verify the baseline solution remains green.
