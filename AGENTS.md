# AGENTS.md

Concise workspace instructions for AI coding agents working on **`gitcg-netcord`**.
For workstation setup (CLI baseline, user-local MCP configuration, and Antigravity skill budget tuning), see [`docs/aci-setup.md`](docs/aci-setup.md). For OpenSpec workflow rules, see [`openspec/config.yaml`](openspec/config.yaml).

## Repository Layout

- Solution: `GitcgNetCord.slnx`
- AppHost & defaults: `src/AppHost/AppHost.csproj`, `src/ServiceDefaults/ServiceDefaults.csproj`
- Discord bot, Core & services: `src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj`, `src/GitcgNetCord.MatchTracker`, `src/GitcgNetCord.InternalApi`, `src/GitcgNetCord.Core`
- Core & rendering libraries: `src/GitcgSkia`, `src/HoyolabHttpClient`, `src/SharedUtils`, `src/GitcgSharp.Shared`
- Test projects (xUnit): `tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`, `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`
- Public player wiki: `docs/wiki/` (keep contributor/agent docs out of `docs/wiki/`)

## Build & Scoped Testing

Prefer running the narrowest matching test project rather than the entire solution on every edit:

```powershell
dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj
dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj
```

Full solution verification (matching CI):

```powershell
dotnet restore GitcgNetCord.slnx
dotnet build GitcgNetCord.slnx --configuration Release --no-restore
dotnet test GitcgNetCord.slnx --configuration Release --no-build
```

## Operational Guardrails

- **Aspire AppHost lifecycle**: Check `aspire` MCP (`list_apphosts` / `list_resources`) or `aspire ps` before building or testing. If a developer-managed AppHost is active, prefer stopping the affected project resources (`main`, `match-tracker`, `internal-api`) via `aspire` MCP or `aspire resource <name> stop` to prevent `MSB3491`/`CS2012` file locks, then restart them when done. Agents may run `aspire start [--isolated] --non-interactive` when no AppHost is running and should stop agent-started instances with `aspire stop --non-interactive` afterward.
- **EF Core migrations**: Application startup never runs runtime migrations. Always generate and apply migrations via `dotnet ef` with explicit `--project` and `--startup-project` flags pointing to `src/GitcgNetCord.MainApp`.
- **MCP tooling**: Use the `aspire` MCP (`aspire agent mcp`) for AppHost status, logs, and telemetry; `context7` for current `.NET 11`, `NetCord`, `SkiaSharp`, `EF Core`, and `Aspire` docs; and `dbx` (when configured locally) to inspect PostgreSQL schema and `__EFMigrationsHistory`.
- **Code & UI invariants**: Ensure all SkiaSharp native objects (`SKBitmap`, `SKCanvas`, `SKImage`, `SKPaint`) are deterministically disposed, route user-facing Discord bot text in `MainApp` through `IBotLocalizer` (`src/GitcgNetCord.Core/Localization/messages.en-US.json` + `messages.vi-VN.json`, keeping `en-US` as default/fallback and developer/operator-only commands like `/update-emojis` English-only; the standalone `GitcgNetCord.Tournament` bot uses Vietnamese with a `VI / EN` Web UI toggle), and follow Conventional Commits (`feat`, `fix`, `refactor`, `docs`).
- **Windows shell note**: Commands on Windows may run in PowerShell 5.1 rather than `pwsh` 7+; avoid `&&`/`||` chaining and POSIX flags (`grep`, `head`, `rm -rf`), or invoke `pwsh` explicitly when available.
