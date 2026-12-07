# Proposal

## Why

Since `release-v2.3.0`, `dev` has accumulated four major completed OpenSpec changes in commit `9ebbdfc`:
1. `separate-match-tracking-service`: extracted shared persistence/domain code into `src/GitcgNetCord.Core`, moved `MatchTrackingWorker` out of `GitcgNetCord.MainApp` into a standalone worker service (`src/GitcgNetCord.MatchTracker`), and added `.github/workflows/tracker-release.yml` (`tracker-v*` -> `ghcr.io/pk9r/gitcg-netcord-tracker`).
2. `direct-match-tracking-channels`: added `/server match-channel add|remove|list`, optional `channel` targeting on `/tcg-track subscribe|unsubscribe`, and EF Core migration `20261207120820_AddDirectMatchTrackingChannels`.
3. `update-aspire-17-0-1`: upgraded Aspire to `17.0.1`, EF Core / Npgsql to `11.0.0`, and removed the explicit `17.6` PostgreSQL container tag pin in `AppHost.cs`.
4. `user-dashboard`: added the `/dashboard` ephemeral Components V2 interactive hub (`DashboardModule`, `DashboardSlashCommand`, `DashboardComponentInteraction`, `UserDashboardService`).

Because `MatchTrackingWorker` no longer runs inside `GitcgNetCord.MainApp`, self-hosters using `/tcg-track` must deploy `GitcgNetCord.MatchTracker` alongside `GitcgNetCord.MainApp`, and database deployments must apply the new EF Core migration under EF Core 11. We are preparing a coordinated **MAJOR** release `release-v3.0.0` for `GitcgNetCord.MainApp` and the inaugural `tracker-v1.0.0` release for `GitcgNetCord.MatchTracker`.

## What Changes

- Update `README.md` and `docs/wiki/Self-Hosting-and-Deployment.md` to document `/dashboard`, `/server match-channel`, the standalone `match-tracker` container (`ghcr.io/pk9r/gitcg-netcord-tracker`, `tracker-v*`), and dual-service Docker Compose deployment & upgrade instructions.
- Update `CHANGELOG.md` to keep `[Unreleased]` empty, add `[3.0.0] - 2026-12-07` (documenting Breaking/Infrastructure Changes, Upgrade & Migration Notes for `20261207120820_AddDirectMatchTrackingChannels` and `MatchTracker` container separation, Added features, Changed items, and `tracker-v1.0.0`), and update footer compare links.
- Run full `Release` pre-flight verification across `GitcgNetCord.slnx` (`dotnet restore`, `dotnet build`, `dotnet test`), EF Core schema-drift check (`dotnet ef migrations has-pending-model-changes`), and publish/container readiness checks for both `MainApp` (`3.0.0`) and `MatchTracker` (`1.0.0`).
- Commit and push `dev`, merge `dev` -> `main` via PR merge commit (preserving ancestry and triggering `sync-wiki.yml`), push `tracker-v1.0.0` and `release-v3.0.0` annotated tags on `main` (monitoring `.github/workflows/tracker-release.yml` and `.github/workflows/docker-release.yml`), sync `origin/main` back to `dev`, and archive `prepare-release-v3-0-0`.

## Capabilities

### New Capabilities
*(None — `prepare-release-v3-0-0` is a release-preparation change with `skip_specs: true`; all feature and infrastructure specs were captured in their respective archived OpenSpec changes.)*

### Modified Capabilities
*(None)*

## Impact

- **Documentation**: Updates `CHANGELOG.md`, `README.md`, and `docs/wiki/Self-Hosting-and-Deployment.md` (synced to GitHub Wiki on merge to `main`).
- **Infrastructure Requirements**: No new infrastructure beyond what was already introduced in `9ebbdfc` (`match-tracker` service sharing PostgreSQL, Redis, and OpenBao; EF Core migration `20261207120820_AddDirectMatchTrackingChannels`).
- **Git & GitHub Releases**: Merges `dev` -> `main` via PR merge commit, publishes `tracker-v1.0.0` (`ghcr.io/pk9r/gitcg-netcord-tracker:tracker-v1.0.0` + `:latest`, GitHub Release `MatchTracker Release v1.0.0`) and `release-v3.0.0` (`ghcr.io/pk9r/gitcg-netcord:release-v3.0.0` + `:latest`, GitHub Release `Release v3.0.0`).
