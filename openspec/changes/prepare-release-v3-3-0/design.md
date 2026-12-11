# Design

## Context

See [proposal.md](proposal.md) for why `release-v3.3.0` (`GitcgNetCord.MainApp`) is being published without bumping `GitcgNetCord.MatchTracker` (`tracker-v1.1.0`). Starting state on `dev` (`d664af8`):
- Completed OpenSpec change: `2026-12-11-add-hoyolab-password-login` (PR #47), plus CodeFactor refactors PR #48 and PR #49.
- Release pipeline:
  - `.github/workflows/docker-release.yml` (`release-v*` -> `ghcr.io/pk9r/gitcg-netcord`, GitHub Release `Release v<version>`)
  - `.github/workflows/sync-wiki.yml` (push to `main` touching `docs/wiki/**`)

## Decisions

1. **MainApp-Only Minor Release (`release-v3.3.0`)**:
   - All changes since `release-v3.2.0` live in `GitcgNetCord.MainApp`, `HoyolabHttpClient`, `GitcgSkia`, `AppHost`, `Directory.Packages.props`, and `docs/wiki`; `GitcgNetCord.Core`, `GitcgNetCord.MatchTracker`, `SharedUtils`, and `GitcgSharp.Shared` are untouched, so `tracker-v1.1.0` stays current without a new tracker tag.
   - No EF Core schema changes were introduced; self-hosted deployments only need reverse-proxy WebSocket/static-asset configuration if opting into `HoyolabWebAuth__PublicBaseUrl`.
2. **Release Process & Branch Hygiene**:
   - Merge `dev` -> `main` via PR merge commit (`--merge`) after `ci.yml` passes, verify `.github/workflows/sync-wiki.yml`, push annotated tag `release-v3.3.0` on `main`, watch `.github/workflows/docker-release.yml`, verify `gh release view release-v3.3.0`, sync `origin/main` back into `dev`, and archive `prepare-release-v3-3-0`.
