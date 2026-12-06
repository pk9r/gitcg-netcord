# Design

## Context

See [proposal.md](proposal.md) for why `v2.1.1` is being prepared now. Observed repository state on `dev`:
- `origin/main` is at `f8a33c1` (`release-v2.1.0`).
- Local `dev` working tree holds:
  - Archived OpenSpec change `2026-12-06-prepare-release-v2-1-0` (and deleted pre-archive `openspec/changes/prepare-release-v2-1-0/`).
  - Archived OpenSpec change `2026-12-07-update-wiki-docs-v2-1` with bilingual player wiki updates under `docs/wiki/**`.
  - Archived OpenSpec change `2026-12-07-allow-daily-report-thread-tcg-track` with code, xUnit tests, updated `docs/wiki/TCG-Match-Tracking*.md`, and synced `openspec/specs/tcg-match-tracking/spec.md`.
  - Untracked `.claude/` directory (local workspace config, excluded from git history).
- `.github/workflows/docker-release.yml` triggers on `release-v*` tags, calls `.github/workflows/ci.yml` (`verify`), builds `src/GitcgNetCord.MainApp/Dockerfile` (`linux/amd64`, passing `APP_VERSION=2.1.1` into `InformationalVersion`), pushes `:release-v2.1.1` and `:latest` to `ghcr.io/pk9r/gitcg-netcord`, and creates GitHub Release `Release v2.1.1`.
- Merging `dev` into `main` also triggers `.github/workflows/sync-wiki.yml` for changes under `docs/wiki/**`.

## Goals / Non-Goals

**Goals:**
- Commit all pending `dev` changes cleanly in logical Conventional Commits while keeping `.claude/` untracked.
- Update `CHANGELOG.md` with `[2.1.1]` summarizing the bot-created thread authorization fix and wiki documentation updates, plus updated comparison links.
- Verify the full `GitcgNetCord.slnx` build and xUnit test suite in `Release` configuration, plus `dotnet publish` / container readiness with version `2.1.1`.
- Merge `dev` into `main` via PR merge commit, tag and push `release-v2.1.1`, verify `docker-release.yml` and `sync-wiki.yml`, and sync `origin/main` back into local `dev`.

**Non-Goals:**
- Modifying C# application logic, EF Core models/migrations, `Dockerfile`, or `.github/workflows/*.yml`.
- Committing local `.claude/` files.

## Decisions

### 1. Ship as patch release `2.1.1` (`release-v2.1.1`)
- **Choice**: Release as `2.1.1` (`release-v2.1.1`), updating `:latest`.
- **Rationale**: Backwards-compatible bugfix (`allow-daily-report-thread-tcg-track`) and wiki documentation updates (`update-wiki-docs-v2-1`) with no breaking changes, no new commands, and no database schema changes since `v2.1.0`.
- **Alternative considered**: `v2.2.0` minor bump. Rejected because no new user-facing capability or schema migration is added.

### 2. Group pending `dev` work into clean Conventional Commits before tagging
- **Choice**: Stage files explicitly by path into focused commits (`docs(wiki)` + archive cleanup for `v2.1.0` / `update-wiki-docs-v2-1`, `fix(tcg-track)` for `allow-daily-report-thread-tcg-track`, and `docs(release)` for `CHANGELOG.md` + `prepare-release-v2-1-1`), leaving `.claude/` untracked.
- **Rationale**: Keeps `git log` and `gh release create --generate-notes` clear while preventing local `.claude/` clutter from entering `main`.

### 3. Merge `dev` -> `main` with `--merge` before tagging `release-v2.1.1`
- **Choice**: Open PR `dev` -> `main`, wait for `ci.yml` (`build-and-test`) to pass, merge using a merge commit (`gh pr merge --merge`), then create and push annotated tag `release-v2.1.1` on `main`.
- **Rationale**: Preserves `release-v2.1.0` ancestry on `main` for generated release notes and triggers `sync-wiki.yml` on `main`.

## Risks / Trade-offs

- [Active Aspire AppHost `main` resource locks build outputs during `Release` verification] → Check `aspire ps` before building/testing; stop only `main` (`aspire resource main stop`), run verification, and restart `main` (`aspire resource main start`) afterward.
- [Untracked `.claude/` accidentally committed] → Stage files explicitly by path rather than `git add -A`.
- [No DB migration required when upgrading from `v2.1.0` to `v2.1.1`] → State explicitly in `CHANGELOG.md` `[2.1.1]` if helpful so operators upgrading from `v2.1.0` know no new EF Core migration is needed (while `v2.0.0` upgraders still require `20261206125324_AddTcgMatchTracking`).

## Migration Plan

1. Commit pending `dev` changes cleanly (wiki updates + archives, `allow-daily-report-thread-tcg-track` fix/tests/spec, leaving `.claude/` untracked).
2. Update `CHANGELOG.md` for `[2.1.1]` and update compare links.
3. Run full `Release` verification on `GitcgNetCord.slnx` and publish check for `2.1.1`, commit release prep, and push `origin dev`.
4. Open PR `dev` -> `main`, wait for CI, merge with `--merge`, and verify `sync-wiki.yml`.
5. Tag `release-v2.1.1` on `main`, push tag, monitor `docker-release.yml`, verify `Release v2.1.1` + GHCR image, and sync `origin/main` back into `dev`.
- **Rollback**: If `docker-release.yml` fails before publishing, fix on `dev`, re-merge, and recreate `release-v2.1.1`; if a runtime regression appears post-release, roll container tag back to `ghcr.io/pk9r/gitcg-netcord:release-v2.1.0`.
