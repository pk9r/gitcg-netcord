# Design

## Context

See `proposal.md` for why `v2.1.0` is being released now. Current repository state observed from git and OpenSpec:
- `origin/main` is at `release-v2.0.0` (`9d99a91`), while `dev` is 5 commits ahead (`skip-unchanged-daily-snapshots`, `add-bilingual-user-wiki`, and archive of `prepare-release-v2-0-0`).
- The local `dev` working tree holds 4 archived-but-uncommitted OpenSpec changes (`add-openbao-approle-auth`, `add-docker-deployment-docs`, `enable-production-docker-healthchecks`, `add-aci-setup-guide`), 1 completed active change (`add-tcg-match-tracking`, `13/13` tasks complete, adding EF Core migration `20261206125324_AddTcgMatchTracking`), plus untracked `.claude/settings.json` and an empty `src/GitcgNetCord.MainApp/libman.json`.
- `.github/workflows/docker-release.yml` triggers on `release-v*` tags, invokes `.github/workflows/ci.yml` (`verify`), builds `src/GitcgNetCord.MainApp/Dockerfile` (`linux/amd64`, passing `APP_VERSION` into `InformationalVersion`), pushes `:release-v2.1.0` and `:latest` to `ghcr.io/pk9r/gitcg-netcord`, and creates a GitHub Release via `gh release create --notes ... --generate-notes`.
- Pushing/merging to `main` also triggers `.github/workflows/sync-wiki.yml` for changes under `docs/wiki/**`.
- Application startup never executes `Database.Migrate()` or `EnsureCreated()`; schema upgrades must be applied explicitly via `dotnet ef database update` or `dotnet ef migrations script --idempotent`.

## Goals / Non-Goals

**Goals:**
- Sync and archive `add-tcg-match-tracking` cleanly, clean up stray untracked files (`src/GitcgNetCord.MainApp/libman.json`), and commit all pending `dev` work in logical Conventional Commits before cutting the release.
- Update `README.md` (`/tcg-track` commands and OpenBao AppRole environment variables) and `CHANGELOG.md` (`[2.1.0]` covering all changes since `release-v2.0.0`, including migration `20261206125324_AddTcgMatchTracking`).
- Verify the full solution builds and passes xUnit tests in `Release` configuration and confirm `GitcgNetCord.MainApp` publishes cleanly with `InformationalVersion=2.1.0`.
- Merge `dev` into `main` via PR merge commit, publish annotated tag `release-v2.1.0`, verify `docker-release.yml` and `sync-wiki.yml`, enrich the GitHub Release notes with the `v2.1.0` Upgrade & Migration Checklist, and sync `origin/main` back into local `dev`.

**Non-Goals:**
- Modifying C# runtime behavior, Discord command handlers, EF Core models/migrations, `Dockerfile`, or `.github/workflows/*.yml`.
- Committing local `.claude/` settings or generating standalone `.sql` migration script files inside the repository.

## Decisions

### 1. Choose `v2.1.0` (`release-v2.1.0`) over `v2.0.1` or `v2.1.0-rc.1`
- **Choice**: Release as minor version `2.1.0` (`release-v2.1.0`), updating `:latest`.
- **Rationale**: The release introduces substantial new backwards-compatible features (`add-tcg-match-tracking` with `/tcg-track`, `skip-unchanged-daily-snapshots`, OpenBao AppRole auth, Production `/health`/`/alive` endpoints + Docker `HEALTHCHECK`, bilingual wiki & self-hosting guides) without breaking existing `v2.0.0` contracts (AppRole falls back to `OPENBAO_TOKEN`, `/health` remains internal to the container, and `AddTcgMatchTracking` is additive).
- **Alternative considered**: Shipping `v2.1.0-rc.1` first. Rejected per user decision to proceed with full `v2.1.0`, though `docker-release.yml` natively supports `-rc.1` prereleases if ever needed later.

### 2. Archive `add-tcg-match-tracking` and commit pending `dev` changes cleanly before release docs
- **Choice**: Sync `tcg-match-tracking` to `openspec/specs/tcg-match-tracking/spec.md` and archive `add-tcg-match-tracking`, remove/exclude empty `src/GitcgNetCord.MainApp/libman.json` and leave `.claude/` untracked, then commit pending `dev` feature/docs changes in logical commits before committing the `v2.1.0` `README.md`/`CHANGELOG.md` release prep.
- **Rationale**: Keeps `git log` readable, ensures `openspec/specs/` accurately reflects `tcg-match-tracking` before `v2.1.0` is tagged, and prevents stray IDE files (`libman.json`) or local agent config (`.claude/`) from entering release history.
- **Alternative considered**: One giant catch-all commit including `libman.json` and `.claude/`. Rejected because it obscures feature history and pollutes the repository.

### 3. Preserve `release-v2.0.0` ancestry via merge commit on `dev` -> `main`
- **Choice**: Open a PR from `dev` to `main`, wait for `ci.yml` (`build-and-test`) to pass, merge with `--merge` (merge commit), and tag `release-v2.1.0` on `main`.
- **Rationale**: Matches `v2.0.0` workflow (`main` holds `release-v2.0.0` at `9d99a91`) so `gh release create --generate-notes` generates accurate commit/PR diffs since `release-v2.0.0`, while `sync-wiki.yml` publishes updated `docs/wiki/**` pages automatically.
- **Alternative considered**: Squash-merge or tagging directly on `dev`. Rejected because squash loses commit ancestry and tagging `dev` leaves `main` and the GitHub Wiki out of date.

### 4. Highlight `AddTcgMatchTracking` migration and AppRole options in `CHANGELOG.md` and Release Notes
- **Choice**: Prepend a clear **Upgrade & Migration Notes** section to `[2.1.0]` in `CHANGELOG.md` and the GitHub Release notes (`gh release edit release-v2.1.0`), directing operators to run `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` (or generate an idempotent SQL script per `Database-and-Redis-Setup`) and noting optional OpenBao AppRole variables.
- **Rationale**: Because `Program.cs` never runs migrations at startup, starting `v2.1.0` without applying `20261206125324_AddTcgMatchTracking` will fail match-tracking queries/writes against PostgreSQL.

## Risks / Trade-offs

- [Aspire AppHost `main` resource running locally locks binaries during `dotnet build`/`test`] -> Check `aspire ps` before running pre-flight verification; stop only `main` (`aspire resource main stop`) and restart it afterward (`aspire resource main start`) without running `aspire start`/`aspire stop`.
- [Working tree contains unrelated local `.claude/` and empty `libman.json`] -> Delete empty `src/GitcgNetCord.MainApp/libman.json` (verify unused) and stage files explicitly by path instead of `git add -A` so `.claude/` stays uncommitted.
- [Production DB missing `20261206125324_AddTcgMatchTracking` on startup] -> Document the mandatory EF Core migration step prominently in `CHANGELOG.md` and `gh release edit release-v2.1.0`.
- [Docker `HEALTHCHECK` or OpenBao AppRole regressions in container image] -> Run full `Release` test suite (including `OpenBaoConfigurationTests` and `ProductionHealthEndpointTests`) and verify `dotnet publish` / `docker build` with `APP_VERSION=2.1.0` before opening the PR.

## Migration Plan

1. Sync & archive `add-tcg-match-tracking`, clean `src/GitcgNetCord.MainApp/libman.json`, and commit all pending `dev` changes cleanly (leaving `.claude/` untracked).
2. Update `README.md` and `CHANGELOG.md` for `v2.1.0`.
3. Run pre-flight verification (`dotnet restore`, `dotnet build -c Release`, `dotnet test -c Release`, plus `dotnet publish` / `docker build` check with `2.1.0`), commit release docs on `dev`, and push `origin dev`.
4. Open PR `dev` -> `main`, confirm CI passes, merge with `--merge`, verify `sync-wiki.yml`, tag `release-v2.1.0` on `main`, and push the tag.
5. Monitor `docker-release.yml` until `verify`, `build-and-push`, and `github-release` succeed, prepend the `v2.1.0` upgrade notes via `gh release edit release-v2.1.0`, and sync `origin/main` back into local `dev`.
- **Rollback**: If `docker-release.yml` fails before publishing, fix on `dev`, re-merge to `main`, and move/recreate `release-v2.1.0`; if a post-release regression occurs, roll back container tag to `ghcr.io/pk9r/gitcg-netcord:release-v2.0.0` (and revert migration `20261206125324_AddTcgMatchTracking` via `dotnet ef database update` to the prior migration if needed) or ship `v2.1.1`.
