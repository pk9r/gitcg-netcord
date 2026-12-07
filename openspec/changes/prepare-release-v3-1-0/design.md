# Design

## Context

See [proposal.md](proposal.md) for why `release-v3.1.0` (`MainApp`) and `tracker-v1.1.0` (`MatchTracker`) are being released together. Starting state on `dev` (`d35eed7`):
- Completed OpenSpec change: `2026-12-07-store-tracked-matches-by-game-uid`.
- Coordinated release pipelines:
  - `.github/workflows/tracker-release.yml` (`tracker-v*` -> `ghcr.io/pk9r/gitcg-netcord-tracker`, GitHub Release `MatchTracker Release v<version>`)
  - `.github/workflows/docker-release.yml` (`release-v*` -> `ghcr.io/pk9r/gitcg-netcord`, GitHub Release `Release v<version>`)

## Decisions

1. **Coordinated Minor Releases (`release-v3.1.0` + `tracker-v1.1.0`)**:
   - EF Core migration `20261207161114_UseGameUidForTrackedMatches` drops `HoyolabAccountId` and `DiscordUserId` from `TrackedMatches` after backfilling `GameUid` and `Region`. Both `GitcgNetCord.MainApp` and `GitcgNetCord.MatchTracker` query and write `TrackedMatches` via `GitcgNetCord.Core`, so both containers must be upgraded together alongside the database migration.
2. **Sequential Tag Publication (`tracker-v1.1.0` first, then `release-v3.1.0`)**:
   - Pushing and completing `tracker-v1.1.0` before pushing `release-v3.1.0` ensures GitHub marks `Release v3.1.0` as the repository's `Latest` release.
3. **Bilingual Wiki & Changelog Alignment**:
   - Update `docs/wiki/TCG-Match-Tracking.md` and `docs/wiki/TCG-Match-Tracking-vi.md` alongside `CHANGELOG.md` before merging `dev` -> `main` (triggering `.github/workflows/sync-wiki.yml`).
