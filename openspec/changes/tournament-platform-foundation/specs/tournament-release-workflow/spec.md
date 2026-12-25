## ADDED Requirements

### Requirement: Per-tournament branch and tag release workflow
The repository SHALL provide `.github/workflows/tournament-release.yml` mirroring existing `tracker-release.yml` and `internal-api-release.yml` conventions to build and publish isolated Docker images per tournament event branch/tag.

#### Scenario: Pushing a valid tournament release tag
- **WHEN** a tag matching `tournament-<slug>-v<major>.<minor>.<patch>[-prerelease]` is pushed (or dispatched via `workflow_dispatch`)
- **THEN** the workflow validates the tag format, runs CI verification, and builds/pushes `ghcr.io/<owner>/gitcg-netcord-tournament:<slug>-<version>` without overwriting `MainApp`, `MatchTracker`, or `InternalApi` images.

#### Scenario: Invalid tag format
- **WHEN** `workflow_dispatch` is triggered with a tag that does not match `^tournament-[a-z0-9-]+-v[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$`
- **THEN** the workflow fails fast before building or pushing any Docker image.

### Requirement: CI verification for tournament release branches
The repository's `.github/workflows/ci.yml` SHALL run build and test verification for pushes and pull requests targeting `tournament/**` branches in addition to `dev` and `main`.

#### Scenario: Pull request targets a tournament event branch
- **WHEN** a pull request is opened against `tournament/star-cup-winter-moon` (or any `tournament/**` branch)
- **THEN** `ci.yml` executes restore, Release build, and unit tests so event-specific customizations are verified before release tagging.
