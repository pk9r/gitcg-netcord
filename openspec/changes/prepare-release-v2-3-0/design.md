# Design

## Context

See [proposal.md](proposal.md) for why `v2.3.0` is being prepared now. Observed repository state on `dev`:
- `origin/main` is at `9f465c4` (merge PR #42, containing `release-v2.2.0` at `118ad3b`).
- Local `dev` is at `769fee5` (`docs(openspec): archive prepare-release-v2-2-0 change`).
- Local `dev` working tree holds the completed and archived `2026-12-07-add-card-stats-image-rendering` OpenSpec change:
  - `src/GitcgSharp.Shared/ImageCreators/CardStats/` (`ICardStatsImageCreator`, `CardStatsRenderData`, `CardStatRenderItem`, `SnapshotTrendPoint`)
  - `src/GitcgSkia/` (`DashboardCardStatsImageCreator`, `ChartsCardStatsImageCreator`, `CardStatsSkiaHelpers`, `ServiceCollectionExtensions.cs`, `GitcgSkia.csproj`)
  - `src/GitcgNetCord.MainApp/` (`CardStatsOutputFormat`, `CardStatsImageCreatorCollection`, `CardSlashCommand.cs`, `CardSnapshotService.cs`, `Extensions.cs`)
  - `tests/` (`CardSlashCommandTests.cs`, `CardSnapshotServiceTests.cs`, `DashboardCardStatsRenderingTests.cs`, `ChartsCardStatsRenderingTests.cs`)
  - `docs/wiki/Card-Stats-and-Reports.md`, `docs/wiki/Card-Stats-and-Reports-vi.md`
  - `openspec/specs/card-stats-image-rendering/`, `openspec/specs/card-periodic-stats/spec.md`, `openspec/specs/card-daily-thread-report/spec.md`, and `openspec/changes/archive/2026-12-07-add-card-stats-image-rendering/`
  - Untracked `.claude/` directory (local workspace configuration, excluded from git history).
- Aspire AppHost (`src/AppHost/AppHost.csproj`) is currently running locally; the `main` resource must be stopped before `Release` build/test and restarted afterward without calling `aspire start` or `aspire stop`.
- `.github/workflows/docker-release.yml` triggers on `release-v*` tags, runs `.github/workflows/ci.yml` (`verify`), builds `src/GitcgNetCord.MainApp/Dockerfile` (`linux/amd64`, passing `APP_VERSION=2.3.0` into `InformationalVersion`), pushes `:release-v2.3.0` and `:latest` to `ghcr.io/pk9r/gitcg-netcord`, and creates GitHub Release `Release v2.3.0`.
- Merging `dev` into `main` triggers `.github/workflows/sync-wiki.yml` for changes under `docs/wiki/**`.

## Goals / Non-Goals

**Goals:**
- Commit all pending `add-card-stats-image-rendering` code, tests, bilingual wiki updates, and archived OpenSpec artifacts on `dev` using clean Conventional Commits while keeping `.claude/` untracked.
- Update `CHANGELOG.md` for `[2.3.0] - 2026-12-07` and update comparison links, keeping `[Unreleased]` empty.
- Verify full `GitcgNetCord.slnx` build and xUnit test suite in `Release` configuration plus `dotnet publish` / container readiness with version `2.3.0`.
- Merge `dev` into `main` via PR merge commit, tag and push `release-v2.3.0`, verify `docker-release.yml` and `sync-wiki.yml`, and sync `origin/main` back into local `dev`.

**Non-Goals:**
- Modifying C# runtime application logic, SkiaSharp renderers, EF Core models/migrations, `Dockerfile`, or `.github/workflows/*.yml`.
- Committing local `.claude/` files or any temporary `.binlog` / scratch files.

## Decisions

### 1. Ship as minor release `2.3.0` (`release-v2.3.0`)
- **Choice**: Release as `2.3.0` (`release-v2.3.0`), updating `:latest`.
- **Rationale**: Per `README.md` versioning guidelines, minor releases add new features (SkiaSharp `/card` `img-dashboard` and `img-charts` rendering, snapshot trend queries) and may include limited default-behavior shifts (`format` defaulting to `img-dashboard`) where backward compatibility remains available via `format: embed` and no infrastructure, API, or EF Core schema breaking changes occur. Matches the `v2.2.0` precedent when `/tcg-track stats` transitioned from 1 embed to 4 embeds.
- **Alternative considered**: `v3.0.0` major bump. Rejected because `v2.0.0` was reserved for `.NET 11` / PostgreSQL / OpenBao / slash command restructuring, and users requiring classic embeds can still pass `format: embed`.

### 2. Stage pending `dev` changes explicitly by path
- **Choice**: Stage all `add-card-stats-image-rendering` files explicitly by path (never `git add -A`) into a clean `feat(card): add SkiaSharp image rendering for /card stats` commit, and commit release artifacts (`CHANGELOG.md`, `openspec/changes/prepare-release-v2-3-0/`) separately (`docs(release): update CHANGELOG for v2.3.0`).
- **Rationale**: Prevents accidental inclusion of untracked `.claude/` workspace files and keeps git history and GitHub generated release notes accurate.

### 3. Merge `dev` -> `main` with `--merge` before tagging `release-v2.3.0`
- **Choice**: Open PR `dev` -> `main`, wait for `.github/workflows/ci.yml` (`build-and-test`) to pass, merge using a merge commit (`gh pr merge --merge`), then create and push annotated tag `release-v2.3.0` on `main`.
- **Rationale**: Preserves `release-v2.2.0` ancestry on `main` for GitHub Release note generation and triggers `.github/workflows/sync-wiki.yml` for the updated `docs/wiki/Card-Stats-and-Reports*.md` pages.

## Risks / Trade-offs

- [Active Aspire AppHost `main` resource locks build outputs during `Release` verification] → Check `aspire ps` before building/testing; stop only `main` (`aspire resource main stop`), run verification, and restart `main` (`aspire resource main start`) afterward.
- [Untracked `.claude/` accidentally committed] → Stage files explicitly by path and verify `git status -s` before committing and pushing.
- [CRLF/LF warning on `CardSlashCommandTests.cs` during staging] → Inspect `git diff --cached --stat` after staging to confirm only intended changes are staged.

## Migration Plan

1. Stage and commit all pending `add-card-stats-image-rendering` files on `dev`.
2. Update `CHANGELOG.md` for `[2.3.0]` and update `[Unreleased]` / `[2.3.0]` compare links.
3. Stop Aspire `main` resource if running, run full `Release` verification on `GitcgNetCord.slnx` and publish/container check for `2.3.0`, then restart `main`.
4. Commit `CHANGELOG.md` and `openspec/changes/prepare-release-v2-3-0/` on `dev` and push `origin dev`.
5. Open PR `dev` -> `main`, wait for CI, merge with `--merge`, and verify `sync-wiki.yml`.
6. Tag `release-v2.3.0` on `main`, push tag, monitor `docker-release.yml`, verify `Release v2.3.0` + GHCR image, and sync `origin/main` back into `dev`.
- **Rollback**: If `docker-release.yml` fails before publishing, fix on `dev`, re-merge, and recreate `release-v2.3.0`; if a runtime regression appears post-release, roll container tag back to `ghcr.io/pk9r/gitcg-netcord:release-v2.2.0`.
