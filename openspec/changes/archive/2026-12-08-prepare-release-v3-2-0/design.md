# Design

## Context

See [proposal.md](proposal.md) for why `release-v3.2.0` (`GitcgNetCord.MainApp`) is being published without bumping `GitcgNetCord.MatchTracker` (`tracker-v1.1.0`). Starting state on `dev` (`788e8da`):
- Completed OpenSpec change: `2026-12-08-store-snapshots-by-game-uid`.
- Release pipeline:
  - `.github/workflows/docker-release.yml` (`release-v*` -> `ghcr.io/pk9r/gitcg-netcord`, GitHub Release `Release v<version>`)

## Decisions

1. **MainApp-Only Minor Release (`release-v3.2.0`)**:
   - `CardSnapshots` is queried and written exclusively by `GitcgNetCord.MainApp`; `GitcgNetCord.MatchTracker` only tracks matches and remains functionally unaffected, so `tracker-v1.1.0` stays current without a new tracker tag.
   - EF Core migration `20261208051914_UseGameUidForCardSnapshots` alters `CardSnapshots` (adding `GameUid`/`Region`, making `DiscordUserId` nullable, backfilling from `HoyolabAccounts`, clearing `DiscordUserId` on system snapshots, deduplicating rows, and dropping `HoyolabAccountId`) and MUST be applied before starting `release-v3.2.0`.
2. **Release Process & Branch Hygiene**:
   - Merge `dev` -> `main` via PR merge commit (`--merge`) after `ci.yml` passes, verify `.github/workflows/sync-wiki.yml`, push annotated tag `release-v3.2.0` on `main`, watch `.github/workflows/docker-release.yml`, sync `origin/main` back into `dev`, and archive `prepare-release-v3-2-0`.
