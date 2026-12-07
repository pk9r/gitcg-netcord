# Design

## Context

See [proposal.md](proposal.md) for why `release-v3.0.0` (`MainApp`) and `tracker-v1.0.0` (`MatchTracker`) are being released together. Starting state on `dev` (`9ebbdfc`):
- Accumulated completed OpenSpec changes: `separate-match-tracking-service`, `direct-match-tracking-channels`, `update-aspire-17-0-1`, and `user-dashboard`.
- Two independent release workflows exist:
  - `.github/workflows/docker-release.yml` (`release-v*` -> `ghcr.io/pk9r/gitcg-netcord`, GitHub Release `Release v<version>`)
  - `.github/workflows/tracker-release.yml` (`tracker-v*` -> `ghcr.io/pk9r/gitcg-netcord-tracker`, GitHub Release `MatchTracker Release v<version>`)

## Decisions

1. **Coordinated Major `release-v3.0.0` + Inaugural `tracker-v1.0.0`**:
   - Removing `MatchTrackingWorker` from `GitcgNetCord.MainApp` requires deploying `GitcgNetCord.MatchTracker` as a separate container for `/tcg-track` polling, accompanied by EF Core 11 / Aspire `17.0.1` and migration `20261207120820_AddDirectMatchTrackingChannels`.
   - `tracker-v1.0.0` matches the inaugural standalone `MatchTracker` convention documented in `.github/workflows/tracker-release.yml`.
2. **Sequential Tag Publication (`tracker-v1.0.0` first, then `release-v3.0.0`)**:
   - Publishing and completing `tracker-v1.0.0` before pushing `release-v3.0.0` ensures GitHub marks `Release v3.0.0` as the repository's `Latest` release.
3. **Documentation & Wiki Alignment**:
   - Updated `README.md` and `docs/wiki/Self-Hosting-and-Deployment.md` alongside `CHANGELOG.md` before merging `dev` -> `main` (triggering `.github/workflows/sync-wiki.yml`).
