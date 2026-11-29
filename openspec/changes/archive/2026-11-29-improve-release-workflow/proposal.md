# Proposal

## Why

The current release pipeline in `.github/workflows/docker-release.yml` relies on outdated Node 20 GitHub Actions (`actions/checkout@v4`, `docker/login-action@v3`), builds Docker images without Buildx layer caching or OCI metadata, performs no build/test verification gate before pushing, unconditionally overwrites `:latest` (even for prereleases), and does not create GitHub Releases. Meanwhile, `.github/workflows/gitcgvn-portainer-webhook.yml` triggers a Portainer webhook for a server that no longer exists, causing unnecessary post-release failures.

## What Changes

- Enable `workflow_call` on `.github/workflows/ci.yml` so the release workflow can reuse the `build-and-test` job as a pre-release verification gate.
- Modernize `.github/workflows/docker-release.yml`:
  - Trigger on `release-v*` tags and `workflow_dispatch` (accepting a tag/ref input), with non-canceling tag `concurrency`.
  - Run the reusable CI `build-and-test` job (`verify`) before building the container image.
  - Upgrade actions to Node 24-compatible majors (`actions/checkout@v7`, `docker/setup-buildx-action@v4`, `docker/login-action@v4`, `docker/metadata-action@v6`, `docker/build-push-action@v7`).
  - Build and push `linux/amd64` images to `ghcr.io` with BuildKit GHA layer caching (`type=gha`), OCI labels, prerelease-aware `:latest` tagging, and `APP_VERSION` build argument injection.
  - Add a `github-release` job that creates a GitHub Release with auto-generated release notes, prerelease flag detection, and the published GHCR image reference and SHA256 digest.
- Optimize `src/GitcgNetCord.MainApp/Dockerfile` to avoid recompiling during `dotnet publish` (`--no-build`) and optionally embed `APP_VERSION` into `InformationalVersion`.
- Remove `.github/workflows/gitcgvn-portainer-webhook.yml` since the target Portainer server no longer exists and no deployment host is currently active.

## Capabilities

### New Capabilities
None. This change updates CI/CD workflows and container build packaging only; runtime bot behavior, Discord commands, database schemas, and external service contracts remain unchanged (`skip_specs: true`).

### Modified Capabilities
None.

## Impact

- **CI/CD & Container Packaging**: Updates `.github/workflows/ci.yml`, `.github/workflows/docker-release.yml`, and `src/GitcgNetCord.MainApp/Dockerfile`; deletes `.github/workflows/gitcgvn-portainer-webhook.yml`.
- **Infrastructure Requirements**: No new databases, caches, or Aspire AppHost resources are required. No active deployment server or Portainer environment is targeted.
- **GitHub Repository State**: After removing `gitcgvn-portainer-webhook.yml`, the retired `gitcgvn` GitHub environment / `PORTAINER_WEBHOOK_URL` secret can optionally be cleaned up by the maintainer.
