# Design

## Context

See [proposal.md](proposal.md) for why `release-v3.4.0` (`GitcgNetCord.MainApp`), `tracker-v1.2.0` (`GitcgNetCord.MatchTracker`), and `internal-api-v1.0.0` (`GitcgNetCord.InternalApi`) are being released together. Starting state on `origin/dev` (`d3b7118`, branched to `release/v3.4.0` in `prepare-release-v3-4-0`):
- Completed OpenSpec changes since `release-v3.3.0`:
  - `2026-12-12-separate-internal-api` (PR #55)
  - `2026-12-12-fix-blazor-web-js-publish` (PR #56)
  - `2026-12-12-skia-image-preview-and-visual-tests` (PR #59)
  - `2026-12-13-improve-match-tracker-reports` (PR #63, Closes #61)
- Open PR #60 (`pk9r/fix-issue-52-forwarded-headers`) is intentionally excluded from this release window.
- Release & automation workflows:
  - `.github/workflows/ci.yml` (full `GitcgNetCord.slnx` build/test + `MainApp` and `MatchTracker` container smoke checks)
  - `.github/workflows/docker-release.yml` (`release-v*` -> `ghcr.io/pk9r/gitcg-netcord`, GitHub Release `Release v<version>`)
  - `.github/workflows/tracker-release.yml` (`tracker-v*` -> `ghcr.io/pk9r/gitcg-netcord-tracker`, GitHub Release `MatchTracker Release v<version>`)
  - `.github/workflows/internal-api-release.yml` (`internal-api-v*` -> `ghcr.io/pk9r/gitcg-netcord-internal-api`, GitHub Release `InternalApi Release v<version>`)
  - `.github/workflows/sync-wiki.yml` (push to `main` touching `docs/wiki/**`)

## Goals / Non-Goals

**Goals:**
- Document `[3.4.0] - 2026-12-13` accurately in `CHANGELOG.md`, highlighting Upgrade & Migration Notes (zero EF Core migrations, plus moving `POST /api/reports/daily/trigger` out of `MainApp` into standalone `GitcgNetCord.InternalApi`).
- Verify solution-wide `Release` build/tests, pending EF Core model state, and `dotnet publish` readiness for all three container entrypoints before tagging.
- Follow the repository's two-hop promotion flow (`release/v3.4.0` -> `dev` -> `main` via `--merge` commits) before publishing the three annotated release tags on `main`.

**Non-Goals:**
- No application source code edits, no EF Core migrations, and no OpenSpec spec deltas (`skip_specs: true`).
- No inclusion of PR #60 (`pk9r/fix-issue-52-forwarded-headers`).
- Server/host rollout (`dncloud4` compose deployment) is handled separately after the GitHub container releases succeed.

## Decisions

1. **Coordinated Three-Service Release (`release-v3.4.0`, `tracker-v1.2.0`, `internal-api-v1.0.0`)**:
   - **MainApp (`release-v3.4.0`)**: Minor bump from `3.3.0` (rather than `4.0.0`) per project versioning decision, carrying interactive `/tcg-track stats` with Skia overview rendering, Blazor static asset publish fixes, and `InternalApi` endpoint removal. Document the `InternalApi` separation prominently under `### Upgrade & Migration Notes` in `CHANGELOG.md`.
   - **MatchTracker (`tracker-v1.2.0`)**: Minor bump from `1.1.0` because `GitcgNetCord.MatchTracker` now depends on `GitcgSharp.Shared` and `GitcgSkia` (`Program.cs`, `.csproj`, `Dockerfile`) to render Skia match cards and Today's W-L / Streak notifications.
   - **InternalApi (`internal-api-v1.0.0`)**: Initial release tag for the extracted `GitcgNetCord.InternalApi` service (`src/GitcgNetCord.InternalApi/Dockerfile`) so deployments upgrading `MainApp` past `v3.3.0` retain `POST /api/reports/daily/trigger`.
2. **Release Branch Promotion & Tagging Order**:
   - Merge `release/v3.4.0` -> `dev` via pull request (`--merge`) once `CHANGELOG.md` and `prepare-release-v3-4-0` are committed and `ci.yml` passes.
   - Open and merge `dev` -> `main` via PR merge commit (`--merge`), verify `.github/workflows/ci.yml` and `.github/workflows/sync-wiki.yml` succeed on `main`.
   - On `main`, create and push annotated tags `release-v3.4.0`, `tracker-v1.2.0`, and `internal-api-v1.0.0`, verify all three release workflows and GitHub Releases (`gh release view`), sync `origin/main` back into `dev`, and archive `prepare-release-v3-4-0`.

## Risks / Trade-offs

- **[Risk] Self-hosted deployments upgrading only `MainApp` to `v3.4.0` lose `POST /api/reports/daily/trigger`** -> Mitigation: Call out the standalone `GitcgNetCord.InternalApi` container (`internal-api-v1.0.0`) clearly in `CHANGELOG.md` `### Upgrade & Migration Notes`.
- **[Risk] `InternalApi` publish readiness is not covered by `ci.yml` `docker-smoke`** -> Mitigation: Include an explicit `dotnet publish` pre-flight check for `GitcgNetCord.InternalApi` alongside `MainApp` and `MatchTracker` in `tasks.md` before merging to `main`.
