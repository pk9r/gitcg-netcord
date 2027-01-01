# gitcg-netcord

Discord Bot & .NET Aspire application for **Genshin Impact Genius Invokation TCG** (deck code rendering, HoYoLAB card statistics & periodic snapshots, daily thread/DM reports, and server management).

## Table of Contents

1. [🤖 Bots](#1--bots)
2. [⚙️ Core Libraries & APIs](#2-️-core-libraries--apis)
3. [📄 Documentation](#3--documentation)
4. [🩹 Support](#4--support)
5. [📜 License](#5--license)
6. [🛠️ Development](#6-%EF%B8%8F-development)

## 1. 🤖 Bots

- [Fischl TCG Bot](https://discord.com/oauth2/authorize?client_id=1205143575155707934): Hosted by [@pk9r](https://github.com/pk9r)

### Key Slash Commands

- **Player Dashboard**: `/dashboard` (interactive Components V2 hub for accounts, snapshots, match tracking, and quick lookups)
- **Deck & Card Lookup**: `/deck`, `/tcg`, `/card`, `/tcg-card`, `/ping`
- **TCG Match Tracking**: `/tcg-track enable|disable`, `/tcg-track subscribe|unsubscribe|destinations`, `/tcg-track stats|history` (periodic match notifications & match-level stats; polling delivered by `GitcgNetCord.MatchTracker`)
- **HoYoLAB Accounts**: `/hoyolab list`, `/hoyolab add`, `/hoyolab remove`, `/hoyolab switch`
- **Card Snapshots & Daily Reports**: `/card-snapshot save|list|daily|delete`, `/card-snapshot report subscribe|unsubscribe|list` (supports guild channels/threads and DMs)
- **Server Administration** (`ManageGuild`): `/server overview show`, `/server invite set|view|remove`, `/server cardcode add|remove|list`, `/server report-channel add|remove|list`, `/server match-channel add|remove|list`
- **Bot Operator Maintenance** *(Application Owner / Team / Configured Operators)*: `/update-emojis` (syncs Discord Application Emojis on initial setup and after new Genshin Impact TCG character patches, and invalidates emoji/card-role caches; see [Self-Hosting & Deployment](https://github.com/pk9r/gitcg-netcord/wiki/Self-Hosting-and-Deployment#5-security--operational-notes))

## 2. ⚙️ Core Libraries & APIs

- [.NET 11 & .NET Aspire 17.0.2](https://learn.microsoft.com/dotnet/aspire/): Distributed app orchestration, health checks, and OpenTelemetry defaults.
- [NetCord](https://github.com/NetCordDev/NetCord): Discord gateway & slash/component interaction framework.
- [SkiaSharp](https://github.com/mono/SkiaSharp): Native cross-platform deck & card image rendering (`SkiaSharp.NativeAssets.Linux.NoDependencies`).
- [Entity Framework Core (Npgsql)](https://www.npgsql.org/efcore/) & [Redis](https://redis.io/): PostgreSQL persistence and Redis `HybridCache` distributed caching.
- [VaultSharp](https://github.com/rajanadar/VaultSharp): OpenBao / HashiCorp Vault KV v2 bootstrapping secret provider.

## 3. 📄 Documentation

- [GitHub Wiki](https://github.com/pk9r/gitcg-netcord/wiki): Comprehensive documentation for the project.
- [Database & Redis Setup](https://github.com/pk9r/gitcg-netcord/wiki/Database-and-Redis-Setup): Preparing PostgreSQL 17.x, Redis, and SQL migrations on a dedicated database server.
- [Self-Hosting & Deployment Guide](https://github.com/pk9r/gitcg-netcord/wiki/Self-Hosting-and-Deployment): Step-by-step Docker deployment guide using `ghcr.io/pk9r/gitcg-netcord` (`bot`) and `ghcr.io/pk9r/gitcg-netcord-tracker` (`match-tracker`).
- [CHANGELOG.md](CHANGELOG.md): Release history, breaking changes, and upgrade notes.

## 4. 🩹 Support

- [Discord Server](https://discord.gg/7ME6bwkQSs): Join for support and discussions.

## 5. 📜 License

Copyright (c) 2025–2027 La Minh Phuc

This repository is released under the [GNU Affero General Public License v3.0 or later](LICENSE) (`AGPL-3.0-or-later`).

### Acknowledgments

- Portions of the design and domain references in this project are inspired by and adapted from open-source **Genius Invokation TCG** work by [Piovium Labs (`piovium`)](https://github.com/piovium) (licensed under `AGPL-3.0-or-later`).

## 6. 🛠️ Development

### Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download) (`11.0.x`)
- Container runtime (Docker / Podman) for local PostgreSQL (Aspire default `postgres:18.3`) and Redis orchestrated by `.NET Aspire`
- [EF Core CLI](https://learn.microsoft.com/ef/core/cli/dotnet) (`dotnet-ef`) for schema migrations

### Running Locally with .NET Aspire

1. Configure your Discord bot token (required at startup) via user secrets, environment variables, or OpenBao:

   ```powershell
   dotnet user-secrets set "Discord:Token" "<your-discord-bot-token>" --project src/GitcgNetCord.MainApp
   ```

   Optional OpenBao KV v2 bootstrapping variables (AppRole `OPENBAO_ROLE_ID` + `OPENBAO_SECRET_ID` is preferred over static `OPENBAO_TOKEN`; when `OPENBAO_ADDR` / `VAULT_ADDR` and credentials are configured, startup enforces a 5-second timeout and fails fast on incomplete AppRole credentials or unreachable/denied OpenBao responses):

   | Variable | Fallback | Default |
   | :--- | :--- | :--- |
   | `OPENBAO_ADDR` | `VAULT_ADDR` | *(optional)* |
   | `OPENBAO_ROLE_ID` | `VAULT_ROLE_ID` | *(optional, preferred with Secret ID)* |
   | `OPENBAO_SECRET_ID` | `VAULT_SECRET_ID` | *(optional, paired with Role ID)* |
   | `OPENBAO_APPROLE_MOUNT` | `VAULT_APPROLE_MOUNT` | `approle` |
   | `OPENBAO_TOKEN` | `VAULT_TOKEN` | *(optional fallback)* |
   | `OPENBAO_NAMESPACE` | `VAULT_NAMESPACE` | *(none)* |
   | `OPENBAO_MOUNT` | `VAULT_MOUNT` | `secret` |
   | `OPENBAO_PATH` | `VAULT_PATH` | `bot` |

   In `src/AppHost/AppHost.cs`, you can also set `AppBuilderOptions:UseRemotePostgres` or `AppBuilderOptions:UseRemoteRedis` to `true` (with matching connection strings `gitcgnetcorddb` / `redis`) instead of local Aspire-managed containers. Note that Aspire 17 uses PostgreSQL `18.3` by default (mounting `/var/lib/postgresql` rather than the pre-18 `/var/lib/postgresql/data` layout), so existing local PostgreSQL 17 dev volumes must be recreated or migrated if switching from an older local volume.

2. Start the AppHost:

   ```powershell
   aspire run
   ```

   *(Or `dotnet run --project src/AppHost/AppHost.csproj`.)*

3. After initial startup (and after Genshin Impact TCG character patches), run `/update-emojis` in Discord as the bot application owner or configured operator so character icons are uploaded and cached cleanly.

### Database Migrations

Application startup **never** runs `Database.Migrate()` or `EnsureCreated()`. Apply EF Core migrations explicitly via CLI before starting against a new or upgraded PostgreSQL database:

```powershell
dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp
```

### Building & Testing

```powershell
dotnet restore GitcgNetCord.slnx
dotnet build GitcgNetCord.slnx --configuration Release --no-restore
dotnet test GitcgNetCord.slnx --configuration Release --no-build
```

### AI Agent Environment & Skills Optimization

For full workstation and Agent-Computer Interface (ACI) setup instructions—covering required CLI tools, MCP servers (`aspire`, `context7`, `dbx`), skill context budgets, and Aspire/EF Core operational guardrails—see [`docs/aci-setup.md`](docs/aci-setup.md) and [`AGENTS.md`](AGENTS.md).

If developing with Antigravity / Gemini AI coding agents, maintain the optimized skill profile to avoid context budget limits dropping core Aspire and C# capabilities:

```powershell
# Check current plugin and skill budget status
pwsh scripts/optimize-agent-skills.ps1 -Status

# Apply the zero-truncation profile (keeps 6 core plugins / 45 skills active, disables 12 auxiliary/on-demand plugins)
pwsh scripts/optimize-agent-skills.ps1 -Apply

# Enable MSBuild or diagnostics plugins on-demand when investigating build/perf issues
pwsh scripts/optimize-agent-skills.ps1 -EnableMsbuild
pwsh scripts/optimize-agent-skills.ps1 -EnableDiag

# Disable them afterward to reclaim context slots
pwsh scripts/optimize-agent-skills.ps1 -DisableMsbuild
pwsh scripts/optimize-agent-skills.ps1 -DisableDiag

# Restore all plugins when switching projects
pwsh scripts/optimize-agent-skills.ps1 -Restore
```

### Versioning & Releases

Follows a `MAJOR.MINOR.PATCH` versioning scheme:

- MAJOR versions can introduce significant, breaking API, infrastructure, or command changes.
- MINOR versions can add new features and may include limited breaking changes that are unlikely to affect most users.
- PATCH versions contain backwards-compatible bug fixes and improvements.

- Pushing a tag matching `release-v<major>.<minor>.<patch>` (or `release-v<major>.<minor>.<patch>-<prerelease>`) from `main` triggers [`.github/workflows/docker-release.yml`](.github/workflows/docker-release.yml), which runs CI tests (`verify`), builds and pushes `ghcr.io/pk9r/gitcg-netcord` (`linux/amd64`, plus `:latest` for non-prereleases), and creates a GitHub Release with generated notes and the image SHA256 digest.
- Pushing a tag matching `tracker-v<major>.<minor>.<patch>` (or `tracker-v<major>.<minor>.<patch>-<prerelease>`) from `main` triggers [`.github/workflows/tracker-release.yml`](.github/workflows/tracker-release.yml), which runs CI tests (`verify`), builds and pushes the standalone `GitcgNetCord.MatchTracker` image `ghcr.io/pk9r/gitcg-netcord-tracker` (`linux/amd64`, plus `:latest` for non-prereleases), and creates a `MatchTracker Release` on GitHub.
