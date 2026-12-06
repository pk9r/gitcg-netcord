# Proposal

## Why

Since `release-v2.0.0`, `dev` has accumulated committed improvements (skipping unchanged daily snapshots, bilingual player wiki + `.github/workflows/sync-wiki.yml`) plus five completed local changes sitting in the working tree (`add-openbao-approle-auth`, `add-docker-deployment-docs`, `enable-production-docker-healthchecks`, `add-aci-setup-guide`, and `add-tcg-match-tracking` with a new EF Core migration). We need to finalize and commit the pending `dev` state, update `README.md` and `CHANGELOG.md` for `v2.1.0`, merge `dev` into `main`, and publish the `release-v2.1.0` release.

## What Changes

- Finalize pending `dev` workspace state before cutting the release: archive `add-tcg-match-tracking` (`13/13` tasks complete, syncing its `tcg-match-tracking` spec), exclude/remove untracked `src/GitcgNetCord.MainApp/libman.json` and avoid committing local `.claude/` clutter unless explicitly intended, and commit all pending changes cleanly on `dev` using Conventional Commits.
- Update `README.md` to document the `/tcg-track` slash command group (`enable`, `disable`, `subscribe`, `unsubscribe`, `destinations`, `stats`, `history`) and OpenBao AppRole environment variables (`OPENBAO_ROLE_ID`/`VAULT_ROLE_ID`, `OPENBAO_SECRET_ID`/`VAULT_SECRET_ID`, `OPENBAO_APPROLE_MOUNT`/`VAULT_APPROLE_MOUNT`).
- Update `CHANGELOG.md` with a `[2.1.0]` release section summarizing all `Added`, `Changed`, and `Fixed` changes since `2.0.0`—including the new `20261206125324_AddTcgMatchTracking` EF Core migration and production `/health`/`/alive` behavior—while keeping `[Unreleased]` ready for future work.
- Run full `Release` pre-flight verification (`dotnet restore`, `dotnet build`, `dotnet test` across `GitcgNetCord.slnx`) and verify container publish/build readiness (`APP_VERSION=2.1.0`).
- Merge `dev` into `main` via PR using a **merge commit** (preserving `release-v2.0.0` ancestry for generated notes and triggering `sync-wiki.yml`), create and push annotated tag `release-v2.1.0`, monitor `.github/workflows/docker-release.yml` (`verify` -> `build-and-push` -> `github-release`), prepend the `v2.1.0` Upgrade & Migration Checklist to the GitHub Release notes, and sync `main` back into `dev`.

## Capabilities

### New Capabilities
*(None — `prepare-release-v2-1-0` is a release-preparation and documentation change with `skip_specs: true`; runtime capabilities belong to their respective changes, including `add-tcg-match-tracking`.)*

### Modified Capabilities
*(None)*

## Impact

- **Documentation**: Updates `README.md` and `CHANGELOG.md` (and syncs `docs/wiki/**` to the GitHub Wiki automatically when merged to `main` via `.github/workflows/sync-wiki.yml`).
- **Infrastructure Requirements**: No new databases, caches, or Aspire AppHost resources are introduced by this release-preparation change; existing PostgreSQL (`17.6`), Redis (`HybridCache`), and optional OpenBao KV v2 resources remain unchanged. However, operators upgrading from `v2.0.0` MUST apply the additive EF Core migration `20261206125324_AddTcgMatchTracking` (from `add-tcg-match-tracking`) via `dotnet ef database update` or `dotnet ef migrations script --idempotent` before starting `v2.1.0`.
- **Git & GitHub Releases**: Archives `add-tcg-match-tracking`, commits pending `dev` changes, merges `dev` -> `main` via PR merge commit, publishes git tag `release-v2.1.0`, pushes `ghcr.io/pk9r/gitcg-netcord:release-v2.1.0` and `:latest`, and creates GitHub Release `Release v2.1.0`.
