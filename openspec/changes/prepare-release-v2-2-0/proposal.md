# Proposal

## Why

Since `release-v2.1.1`, `dev` has accumulated two completed and archived OpenSpec feature/hardening changes sitting in the working tree (`harden-update-emojis-and-docs` and `enhance-tcg-track-stats`) along with the `prepare-release-v2-1-1` archive relocation. We need to synchronize the Vietnamese player wiki guide for `/tcg-track stats`, commit all pending `dev` work cleanly, update `CHANGELOG.md` for `v2.2.0`, run full `Release` pre-flight verification, merge `dev` into `main`, and publish `release-v2.2.0`.

## What Changes

- Sync `docs/wiki/TCG-Match-Tracking-vi.md` with the English `docs/wiki/TCG-Match-Tracking.md` updates for the 4-embed `/tcg-track stats` response and `character`, `min_games`, and `match_type` autocomplete options.
- Stage and commit all pending `dev` changes (`prepare-release-v2-1-1` archive cleanup, `harden-update-emojis-and-docs` code/tests/docs/specs, and `enhance-tcg-track-stats` code/tests/docs/specs) in clean Conventional Commits while keeping untracked `.claude/` local files excluded.
- Update `CHANGELOG.md` to promote `[Unreleased]` items (`harden-update-emojis-and-docs`) and add `enhance-tcg-track-stats` under a `[2.2.0] - 2026-12-07` section (grouped into `Added`, `Changed`, and `Fixed`, noting no new EF Core migration beyond `v2.1.0`), updating footer compare links while keeping `[Unreleased]` empty.
- Run full `Release` pre-flight verification (`dotnet restore`, `dotnet build`, `dotnet test` across `GitcgNetCord.slnx`) and verify publish/container readiness with version `2.2.0`.
- Merge `dev` into `main` via PR using a **merge commit** (preserving `release-v2.1.1` ancestry and triggering `.github/workflows/sync-wiki.yml`), create and push annotated tag `release-v2.2.0`, monitor `.github/workflows/docker-release.yml` (`verify` -> `build-and-push` -> `github-release`), and sync `origin/main` back into `dev`.

## Capabilities

### New Capabilities
*(None — `prepare-release-v2-2-0` is a release-preparation change with `skip_specs: true`; runtime behavior changes were already captured and synced in `harden-update-emojis-and-docs` and `enhance-tcg-track-stats`.)*

### Modified Capabilities
*(None)*

## Impact

- **Documentation**: Updates `docs/wiki/TCG-Match-Tracking-vi.md` and `CHANGELOG.md` (and syncs `docs/wiki/**` updates to the GitHub Wiki upon merge to `main` via `.github/workflows/sync-wiki.yml`).
- **Infrastructure Requirements**: No new infrastructure requirements (no new databases, caches, Aspire AppHost resources, or EF Core schema migrations since `v2.1.0`).
- **Git & GitHub Releases**: Commits pending `dev` work, merges `dev` -> `main` via PR merge commit, publishes annotated git tag `release-v2.2.0`, pushes `ghcr.io/pk9r/gitcg-netcord:release-v2.2.0` and `:latest`, and creates GitHub Release `Release v2.2.0`.
