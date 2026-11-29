# Proposal

## Why

The `dev` branch has accumulated ~50 commits and major platform upgrades since `release-v1.6.1` (and 60 commits ahead of `origin/main`, which is still at `release-v1.5.1`), including breaking infrastructure, runtime, and command changes. We need to document these changes in `README.md` and `CHANGELOG.md`, synchronize `main` via a pull request, and publish the `release-v2.0.0` tag through the modernized CI/CD release pipeline.

## What Changes

- Update `README.md` to reflect the current `.NET 11` / `.NET Aspire 17.0` stack, PostgreSQL + Redis + OpenBao configuration requirements, bot capabilities/commands, and release workflow overview.
- Add `CHANGELOG.md` following Keep a Changelog / Conventional Commits structure covering `2.0.0` (with **BREAKING** runtime, infrastructure, and slash command changes since `1.6.1`) and historical `1.x` releases.
- Run release pre-flight verification (`dotnet restore`, `Release` build, and `dotnet test` across `GitcgNetCord.slnx`).
- **BREAKING** Release `v2.0.0` via PR merge from `dev` to `main` (using a merge commit to preserve `release-v1.6.1` ancestry for automated release notes), create and push annotated tag `release-v2.0.0`, verify the `docker-release.yml` pipeline (`verify` -> `build-and-push` -> `github-release`), and enrich the generated GitHub Release notes with the `v2.0.0` upgrade checklist (no migration script file generated).

## Capabilities

### New Capabilities
None. This change updates project documentation (`README.md`, `CHANGELOG.md`) and executes the `v2.0.0` release process without introducing new runtime capabilities (`skip_specs: true`).

### Modified Capabilities
None. Existing runtime requirements and OpenSpec capabilities remain unchanged.

## Impact

- **Documentation**: Updates `README.md` and creates `CHANGELOG.md`.
- **Infrastructure Requirements**: No new infrastructure resources are introduced by this release-preparation change; however, `v2.0.0` release notes must highlight existing `.NET 11`, PostgreSQL (8 new EF Core migrations applied via `dotnet ef`), Redis distributed cache, and OpenBao (`OPENBAO_ADDR`/`OPENBAO_TOKEN` or `VAULT_*`) operational requirements.
- **Git & GitHub Releases**: Synchronizes `main` with `dev` via pull request, publishes `release-v2.0.0` git tag, pushes `ghcr.io/pk9r/gitcg-netcord:release-v2.0.0` and `:latest`, and creates GitHub Release `Release v2.0.0`.
