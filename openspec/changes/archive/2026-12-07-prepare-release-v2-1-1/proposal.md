# Proposal

## Why

Since `release-v2.1.0`, `dev` has two completed and archived OpenSpec changes sitting in the working tree: `update-wiki-docs-v2-1` (player wiki documentation updates under `docs/wiki/`) and `allow-daily-report-thread-tcg-track` (allowing active daily-report subscribers to run `/tcg-track subscribe` and `/tcg-track unsubscribe` inside bot-created daily report threads), along with the archive relocation of `prepare-release-v2-1-0`. We need to commit these pending `dev` changes cleanly, update `CHANGELOG.md` for `v2.1.1`, run full `Release` pre-flight verification, merge `dev` into `main`, and publish `release-v2.1.1`.

## What Changes

- Commit the pending `dev` changes (`allow-daily-report-thread-tcg-track` code, unit tests, synced `openspec/specs/tcg-match-tracking/spec.md`, `update-wiki-docs-v2-1` wiki updates, and OpenSpec archive entries) in clean Conventional Commits while keeping untracked `.claude/` local configuration excluded.
- Update `CHANGELOG.md` with a `[2.1.1]` release section documenting the `/tcg-track` bot-created daily report thread permission fix and wiki documentation updates since `release-v2.1.0`, updating the footer compare links while keeping `[Unreleased]` empty.
- Run full `Release` pre-flight verification (`dotnet restore`, `dotnet build`, `dotnet test` across `GitcgNetCord.slnx`) and verify publish/container readiness with version `2.1.1`.
- Merge `dev` into `main` via PR using a **merge commit** (preserving `release-v2.1.0` ancestry for generated notes and triggering `.github/workflows/sync-wiki.yml`), create and push annotated tag `release-v2.1.1`, monitor `.github/workflows/docker-release.yml` (`verify` -> `build-and-push` -> `github-release`), and sync `origin/main` back into `dev`.

## Capabilities

### New Capabilities
*(None — `prepare-release-v2-1-1` is a release-preparation change with `skip_specs: true`; runtime behavior changes were already captured and synced in `allow-daily-report-thread-tcg-track`.)*

### Modified Capabilities
*(None)*

## Impact

- **Documentation**: Updates `CHANGELOG.md` (and syncs `docs/wiki/**` changes to the GitHub Wiki upon merge to `main` via `.github/workflows/sync-wiki.yml`).
- **Infrastructure Requirements**: No new infrastructure requirements (no new databases, caches, Aspire AppHost resources, or EF Core schema migrations since `v2.1.0`).
- **Git & GitHub Releases**: Commits pending `dev` work, merges `dev` -> `main` via PR merge commit, publishes annotated git tag `release-v2.1.1`, pushes `ghcr.io/pk9r/gitcg-netcord:release-v2.1.1` and `:latest`, and creates GitHub Release `Release v2.1.1`.
