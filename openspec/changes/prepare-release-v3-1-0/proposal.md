# Proposal

## Why

Since `release-v3.0.0` and `tracker-v1.0.0`, `dev` has completed the `store-tracked-matches-by-game-uid` OpenSpec change (commit `d35eed7`), which moves `TrackedMatches` persistence from per-link `HoyolabAccountId`/`DiscordUserId` keys to in-game `GameUid` and `Region` with EF Core migration `20261207161114_UseGameUidForTrackedMatches`, deduplicates shared-UID polling across Discord accounts, and authorizes stats-inclusion toggles via active HoYoLAB account links.

Because both `GitcgNetCord.MainApp` and `GitcgNetCord.MatchTracker` share `GitcgNetCord.Core` and the PostgreSQL `TrackedMatches` table, both services must be released together as coordinated minor releases (`release-v3.1.0` and `tracker-v1.1.0`).

## What Changes

- Update `CHANGELOG.md` to keep `[Unreleased]` empty, add `[3.1.0] - 2026-12-08` (documenting coordinated `tracker-v1.1.0` release, Upgrade & Migration Notes for `20261207161114_UseGameUidForTrackedMatches`, `TrackedMatches` schema/ownership changes, shared-UID deduplication, and toggle authorization), and update footer compare links.
- Update bilingual player wiki guides (`docs/wiki/TCG-Match-Tracking.md` and `docs/wiki/TCG-Match-Tracking-vi.md`) to clarify that tracked match history is stored by game UID (persisting across Discord account changes/re-links) and that stats toggles require an active linked account for that UID.
- Run full `Release` pre-flight verification across `GitcgNetCord.slnx` (`dotnet ef migrations has-pending-model-changes`, `dotnet restore`, `dotnet build`, `dotnet test`, and `dotnet publish` readiness for `MainApp` `3.1.0` and `MatchTracker` `1.1.0`).
- Commit and push `dev`, merge `dev` -> `main` via PR merge commit (preserving ancestry and triggering `sync-wiki.yml`), push annotated tags `tracker-v1.1.0` and `release-v3.1.0` on `main` (monitoring `.github/workflows/tracker-release.yml` and `.github/workflows/docker-release.yml`), sync `origin/main` back to `dev`, and archive `prepare-release-v3-1-0`.

## Capabilities

### New Capabilities
*(None — `prepare-release-v3-1-0` is a release-preparation change with `skip_specs: true`; functional specs were merged in `2026-12-07-store-tracked-matches-by-game-uid`.)*

### Modified Capabilities
*(None)*

## Impact

- **Documentation**: Updates `CHANGELOG.md`, `docs/wiki/TCG-Match-Tracking.md`, and `docs/wiki/TCG-Match-Tracking-vi.md` (synced to GitHub Wiki on merge to `main`).
- **Infrastructure Requirements**: No new services beyond `MainApp` and `MatchTracker`; deployments must apply EF Core migration `20261207161114_UseGameUidForTrackedMatches` before starting `release-v3.1.0` / `tracker-v1.1.0`.
- **Git & GitHub Releases**: Merges `dev` -> `main` via PR merge commit and publishes `tracker-v1.1.0` (`ghcr.io/pk9r/gitcg-netcord-tracker:tracker-v1.1.0` + `:latest`, GitHub Release `MatchTracker Release v1.1.0`) and `release-v3.1.0` (`ghcr.io/pk9r/gitcg-netcord:release-v3.1.0` + `:latest`, GitHub Release `Release v3.1.0`).
