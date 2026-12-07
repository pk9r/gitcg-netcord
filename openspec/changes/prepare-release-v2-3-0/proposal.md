# Proposal

## Why

Since `release-v2.2.0`, the `dev` working tree has accumulated the completed and archived `add-card-stats-image-rendering` OpenSpec feature change (SkiaSharp Dashboard and Charts PNG rendering for `/card`, snapshot range trend queries, and bilingual English/Vietnamese player wiki updates). We need to commit the pending `dev` work cleanly, update `CHANGELOG.md` for `v2.3.0`, run full `Release` pre-flight verification, merge `dev` into `main`, and publish `release-v2.3.0`.

## What Changes

- Stage and commit all pending `dev` changes from `add-card-stats-image-rendering` (`CardSlashCommand`, `CardSnapshotService`, `CardStatsOutputFormat`, `CardStatsImageCreatorCollection`, `Extensions.cs`, `GitcgSharp.Shared` and `GitcgSkia` card-stats renderers, xUnit tests, bilingual `docs/wiki/Card-Stats-and-Reports*.md`, updated `openspec/specs/`, and `openspec/changes/archive/2026-12-07-add-card-stats-image-rendering/`) in clean Conventional Commits while keeping untracked `.claude/` local files excluded.
- Update `CHANGELOG.md` to add a `[2.3.0] - 2026-12-07` section documenting the new `/card` SkiaSharp Dashboard (`img-dashboard` default) and Charts (`img-charts`) PNG rendering, the **BREAKING (Default Behavior)** change from default 3-embed output to `img-dashboard` PNG (while preserving `format: embed`), snapshot range trend queries, and bilingual wiki documentation updates (noting no new EF Core database migration beyond `v2.1.0`), and update footer compare links while keeping `[Unreleased]` empty.
- Run full `Release` pre-flight verification (`dotnet restore`, `dotnet build`, `dotnet test` across `GitcgNetCord.slnx`) and verify publish/container readiness with version `2.3.0`.
- Merge `dev` into `main` via PR using a **merge commit** (preserving `release-v2.2.0` ancestry and triggering `.github/workflows/sync-wiki.yml`), create and push annotated tag `release-v2.3.0`, monitor `.github/workflows/docker-release.yml` (`verify` -> `build-and-push` -> `github-release`), and sync `origin/main` back into `dev`.

## Capabilities

### New Capabilities
*(None — `prepare-release-v2-3-0` is a release-preparation change with `skip_specs: true`; runtime behavior changes were already captured and archived in `add-card-stats-image-rendering`.)*

### Modified Capabilities
*(None)*

## Impact

- **Documentation**: Updates `CHANGELOG.md` (and syncs existing `docs/wiki/Card-Stats-and-Reports*.md` updates to the GitHub Wiki upon merge to `main` via `.github/workflows/sync-wiki.yml`).
- **Infrastructure Requirements**: No new infrastructure requirements (no new databases, caches, Aspire AppHost resources, or EF Core schema migrations since `v2.1.0`).
- **Git & GitHub Releases**: Commits pending `dev` work, merges `dev` -> `main` via PR merge commit, publishes annotated git tag `release-v2.3.0`, pushes `ghcr.io/pk9r/gitcg-netcord:release-v2.3.0` and `:latest`, and creates GitHub Release `Release v2.3.0`.
