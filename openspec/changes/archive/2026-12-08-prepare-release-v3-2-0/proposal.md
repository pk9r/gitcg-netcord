# Proposal

## Why

Since `release-v3.1.0`, `dev` has completed the `store-snapshots-by-game-uid` OpenSpec change (commit `788e8da`), which migrates `CardSnapshots` ownership from `HoyolabAccountId` to in-game `GameUid` and `Region` (with nullable `DiscordUserId` for `UserCustom` snapshots) via EF Core migration `20261208051914_UseGameUidForCardSnapshots`, enables daily and version snapshot capture plus daily report delivery for non-active linked accounts, deduplicates HoYoLAB polling across multiple links sharing a game UID with credential fallback, and adds an optional `account` UID parameter to `/card-snapshot daily`.

Because `GitcgNetCord.MatchTracker` does not query or modify `CardSnapshots`, only `GitcgNetCord.MainApp` needs a minor release (`release-v3.2.0`), while `GitcgNetCord.MatchTracker` remains at `tracker-v1.1.0`.

## What Changes

- Update `CHANGELOG.md` to keep `[Unreleased]` empty, add `[3.2.0] - 2026-12-08` (documenting Upgrade & Migration Notes for `20261208051914_UseGameUidForCardSnapshots`, `CardSnapshots` UID-keyed storage, non-active account snapshot capture & reporting, shared-UID deduplication/credential fallback, and `/card-snapshot daily account:<uid>`), and update footer compare links.
- Run full `Release` pre-flight verification across `GitcgNetCord.slnx` (`dotnet ef migrations has-pending-model-changes`, `dotnet restore`, `dotnet build`, `dotnet test`, and `dotnet publish` readiness for `GitcgNetCord.MainApp` `3.2.0`).
- Commit and push `dev`, merge `dev` -> `main` via PR merge commit (preserving ancestry and triggering `.github/workflows/sync-wiki.yml`), create and push annotated tag `release-v3.2.0` on `main` (monitoring `.github/workflows/docker-release.yml`), verify the GitHub Release, sync `origin/main` back to `dev`, and archive `prepare-release-v3-2-0`.

## Capabilities

### New Capabilities
*(None — `prepare-release-v3-2-0` is a release-preparation change with `skip_specs: true`; functional specs were merged in `2026-12-08-store-snapshots-by-game-uid`.)*

### Modified Capabilities
*(None)*

## Impact

- **Documentation**: Updates `CHANGELOG.md` (with `docs/wiki/Card-Stats-and-Reports.md` and `docs/wiki/Card-Stats-and-Reports-vi.md` already updated in `788e8da` and synced to GitHub Wiki on merge to `main`).
- **Infrastructure Requirements**: No new services; deployments must apply EF Core migration `20261208051914_UseGameUidForCardSnapshots` before starting `release-v3.2.0`. `GitcgNetCord.MatchTracker` remains unchanged on `tracker-v1.1.0`.
- **Git & GitHub Releases**: Merges `dev` -> `main` via PR merge commit and publishes `release-v3.2.0` (`ghcr.io/pk9r/gitcg-netcord:release-v3.2.0` + `:latest`, GitHub Release `Release v3.2.0`).
