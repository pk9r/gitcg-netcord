# Proposal

## Why

Since `release-v3.2.0`, `dev` has completed PR #47 (`add-hoyolab-password-login`, adding the Redis-backed Blazor Interactive Server + Fluent UI v5 web HoYoLAB password login flow at `/auth/hoyolab` with GeeTest v3, Email OTP, Discord completion notices, reverse-proxy support, and bilingual wiki/deployment docs, plus fixing local Aspire dev connection strings in `src/AppHost/appsettings.Development.json`), PR #48 (`refactor/hoyolab-auth-codefactor`), and PR #49 (`refactor/charts-card-stats-codefactor`, decomposing `ChartsCardStatsImageCreator` into modular panel renderers).

Because there are no breaking changes, no EF Core schema migrations, and no functional changes to `GitcgNetCord.Core` or `GitcgNetCord.MatchTracker`, this ships as a backward-compatible minor release for `GitcgNetCord.MainApp` (`release-v3.3.0`), while `GitcgNetCord.MatchTracker` remains at `tracker-v1.1.0`.

## What Changes

- Update `CHANGELOG.md` to keep `[Unreleased]` empty, add `[3.3.0] - 2026-12-11` (documenting Upgrade & Deployment Notes for optional `HoyolabWebAuth__PublicBaseUrl` / reverse-proxy WebSocket forwarding and zero new DB migrations, `add-hoyolab-password-login` web auth, CodeFactor refactors for HoYoLAB auth & `ChartsCardStatsImageCreator`, and `AppHost` `127.0.0.1` dev fix), and update footer compare links.
- Run full `Release` pre-flight verification across `GitcgNetCord.slnx` (`dotnet ef migrations has-pending-model-changes`, `dotnet restore`, `dotnet build`, `dotnet test`, and `dotnet publish` readiness for `GitcgNetCord.MainApp` `3.3.0`).
- Commit and push `dev`, merge `dev` -> `main` via PR merge commit (preserving ancestry and triggering `.github/workflows/sync-wiki.yml`), create and push annotated tag `release-v3.3.0` on `main` (monitoring `.github/workflows/docker-release.yml`), verify GitHub Release `Release v3.3.0`, sync `origin/main` back into `dev`, and archive `prepare-release-v3-3-0`.

## Capabilities

### New Capabilities
*(None — `prepare-release-v3-3-0` is a release-preparation change with `skip_specs: true`; functional specs were merged in `2026-12-11-add-hoyolab-password-login`.)*

### Modified Capabilities
*(None)*

## Impact

- **Documentation**: Updates `CHANGELOG.md` (`docs/wiki/HoYoLAB-Account-Management.md`, `docs/wiki/HoYoLAB-Account-Management-vi.md`, and `docs/wiki/Self-Hosting-and-Deployment.md` were already updated on `dev` and sync to GitHub Wiki on merge to `main`).
- **Infrastructure Requirements**: No new database tables or EF Core migrations. Optional `HoyolabWebAuth__PublicBaseUrl` and HTTPS reverse-proxy WebSocket forwarding (`/_blazor`) enable `/auth/hoyolab`. `GitcgNetCord.MatchTracker` remains unchanged on `tracker-v1.1.0`.
- **Git & GitHub Releases**: Merges `dev` -> `main` via PR merge commit and publishes `release-v3.3.0` (`ghcr.io/pk9r/gitcg-netcord:release-v3.3.0` + `:latest`, GitHub Release `Release v3.3.0`).
