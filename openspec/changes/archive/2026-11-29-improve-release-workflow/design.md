# Design

## Context

See `proposal.md` for motivation. The repository currently has:
- `.github/workflows/ci.yml`: Runs on `ubuntu-latest` with Node 24-compatible actions (`actions/checkout@v7`, `actions/setup-dotnet@v6`, `actions/upload-artifact@v7`), targeting `.NET 11.0.x` to restore, build (`Release`), and test `GitcgNetCord.slnx`.
- `.github/workflows/docker-release.yml`: Triggers on `push.tags: ['release*']`, checks out with `actions/checkout@v4`, logs into `ghcr.io` with `docker/login-action@v3`, and runs raw `docker build` / `docker push` CLI commands for `src/GitcgNetCord.MainApp/Dockerfile`, unconditionally pushing both `:<TAG>` and `:latest`.
- `.github/workflows/gitcgvn-portainer-webhook.yml`: Triggers via `workflow_run` on completion of `docker-release.yml` and calls `curl -X POST` against `PORTAINER_WEBHOOK_URL` in the `gitcgvn` environment, which points to a decommissioned server.
- `src/GitcgNetCord.MainApp/Dockerfile`: Multi-stage Alpine `.NET 11.0` Dockerfile (`base`, `build`, `publish`, `final`) that runs `dotnet restore`, `dotnet build -o /app/build`, and `dotnet publish -o /app/publish /p:UseAppHost=false`.
- Historical release tags follow `release-v<major>.<minor>.<patch>` (e.g., `release-v1.6.0`, `release-v1.6.1`).

## Goals / Non-Goals

**Goals:**
- Prevent broken releases by gating container builds behind the existing `.NET 11` CI build and xUnit test suite.
- Accelerate Docker releases with BuildKit GitHub Actions layer caching (`type=gha`) and eliminate redundant compilation in `Dockerfile`.
- Produce standards-compliant `linux/amd64` container artifacts on GHCR with OCI metadata labels, prerelease-safe `:latest` tagging, and embedded `InformationalVersion`.
- Publish automated GitHub Releases with generated release notes and the published image digest.
- Remove dead deployment automation targeting the decommissioned Portainer host.

**Non-Goals:**
- Multi-architecture (`linux/arm64`) image builds (deferred until an ARM deployment host is needed; avoids slow QEMU emulation for .NET builds).
- Automated deployment to a new server, Portainer instance, or cloud host (no active server exists yet).
- Container vulnerability scanning, SBOM attestation, or cosign image signing (can be added as follow-up steps later).

## Decisions

### Decision 1: Reuse `.github/workflows/ci.yml` via `workflow_call` as the Release Verification Gate
- **Choice**: Add `workflow_call` (with an optional `ref` string input) to `.github/workflows/ci.yml` and invoke it as the first `verify` job in `docker-release.yml`. Update `ci.yml`'s top-level `concurrency` to `group: ci-${{ github.event_name == 'workflow_call' && github.run_id || github.ref }}` and `cancel-in-progress: ${{ github.event_name != 'workflow_call' }}`.
- **Rationale**: Reusing `ci.yml` ensures a single source of truth for restore/build/test commands, NuGet caching, and `.trx` artifact uploads without duplicating workflow steps. Passing `inputs.ref` lets `workflow_dispatch` test and release an explicit tag cleanly. Adjusting the `concurrency` group avoids a known GitHub Actions pitfall where `github.workflow` inside a reusable workflow evaluates to the *caller's* workflow name—which with `cancel-in-progress: true` could cancel the caller run itself.
- **Alternative Considered**: Copying `restore`/`build`/`test` steps directly into `docker-release.yml` (rejected due to duplicated maintenance) or checking GitHub check-run API status for the tagged commit (rejected because tag pushes from local machines or `workflow_dispatch` may not have a prior CI run on that exact commit).

### Decision 2: Modernize Docker Build & Metadata in `docker-release.yml` (`linux/amd64` Only)
- **Choice**: Replace raw `docker build`/`docker push` shell commands with `actions/checkout@v7`, `docker/setup-buildx-action@v4`, `docker/login-action@v4`, `docker/metadata-action@v6`, and `docker/build-push-action@v7`, configured with:
  - `platforms: linux/amd64`
  - `cache-from: type=gha` and `cache-to: type=gha,mode=max`
  - A tag-parsing step (`resolve-tag`) supporting both `push` (`release-v*` tags) and `workflow_dispatch` (`tag` input), computing:
    - `tag`: exact tag name (e.g., `release-v1.6.1`)
    - `version`: semver extracted by stripping `release-v` (e.g., `1.6.1`, or `1.7.0-rc.1`)
    - `is_prerelease`: `true` when `version` contains `-`, otherwise `false`
  - Explicit `docker/metadata-action@v6` tags:
    - `type=raw,value=${{ steps.resolve-tag.outputs.tag }}` (preserves backward-compatible `release-v*` GHCR tag)
    - `type=raw,value=latest,enable=${{ steps.resolve-tag.outputs.is_prerelease == 'false' }}`
- **Rationale**: `docker/metadata-action`'s built-in `semver` type strips only a leading `v`, not `release-v`. Deriving `version` and `is_prerelease` explicitly guarantees exact `release-v*` tag preservation, prevents prereleases from overwriting `:latest`, and still leverages `metadata-action` for standard OCI labels (`org.opencontainers.image.source`, `version`, `revision`, `created`). Using `@v7`/`@v6`/`@v4` aligns with Node 24 runtime support alongside `ci.yml`.
- **Alternative Considered**: Switching repo tag convention from `release-v*` to `v*` (rejected to preserve existing release tag history and muscle memory), or adding `linux/arm64` (rejected per maintainer preference to keep `amd64`-only fast builds).

### Decision 3: Optimize `src/GitcgNetCord.MainApp/Dockerfile` for Version Injection and Restore Reuse
- **Choice**: Keep the existing multi-stage layout (`base` -> `build` -> `publish` -> `final`) for Visual Studio Container Tools compatibility, add `ARG APP_VERSION` to the `build`/`publish` stages so `-p:InformationalVersion="$APP_VERSION"` is passed when `APP_VERSION` is non-empty, and pass `--no-restore` on `dotnet publish` (or `--no-build` only if output paths align).
- **Rationale**: Currently, `Dockerfile` runs `dotnet restore` (line 22), `dotnet build -o /app/build` (line 25), and `dotnet publish` (line 30) without `--no-restore`. Because `dotnet build` overrides `-o /app/build`, `dotnet publish --no-build` would fail looking for outputs in the default `bin/` path unless the custom `-o` is removed or matched; using `--no-restore` (or aligning output paths and verifying with a local `docker build` / `dotnet publish` check) safely avoids redundant NuGet resolution while preserving Visual Studio's fast-mode `build` target contract. Injecting `APP_VERSION` via POSIX `${APP_VERSION:+-p:InformationalVersion="$APP_VERSION"}` keeps local builds without build-args unaffected.
- **Alternative Considered**: Removing the `build` stage entirely (rejected because VS Container Tools fast mode targets the `build` stage).

### Decision 4: Automated GitHub Release Job (`github-release`)
- **Choice**: Add a `github-release` job (`needs: [verify, build-and-push]`, `permissions: contents: write`) using the pre-installed `gh` CLI on `ubuntu-latest` (`GH_TOKEN: ${{ github.token }}`) to run `gh release create` with `--generate-notes`, `--verify-tag`, conditional `--prerelease`, and release notes containing the GHCR pull reference and `build-and-push` SHA256 `digest` output. If a release for that tag already exists (e.g., on `workflow_dispatch` re-run), handle idempotently via `gh release view` / `gh release edit` or skip creation cleanly.
- **Rationale**: Uses built-in GitHub CLI with minimal `GITHUB_TOKEN` permissions instead of adding a third-party release action, automatically leverages the repository's Conventional Commits history for release notes, and records the immutable image digest alongside the tag.
- **Alternative Considered**: Using `softprops/action-gh-release` (unnecessary third-party dependency when `gh` is pre-installed on `ubuntu-latest`).

### Decision 5: Delete `.github/workflows/gitcgvn-portainer-webhook.yml`
- **Choice**: Remove `.github/workflows/gitcgvn-portainer-webhook.yml` completely rather than disabling its trigger. Also set non-canceling `concurrency` on `docker-release.yml` (`group: release-${{ github.ref }}`, `cancel-in-progress: false`).
- **Rationale**: The target Portainer server no longer exists and no deployment host is active; keeping a dead `workflow_run` file creates noisy failed runs after every release. When a future hosting target is chosen, a dedicated deployment job or workflow matching the actual host can be introduced cleanly.

## Risks / Trade-offs

- [Risk: `workflow_dispatch` invoked with a non-existent tag or branch ref] → **Mitigation**: Validate in `resolve-tag` that the resolved tag exists (`git rev-parse -q --verify "refs/tags/$TAG"`) before pushing or creating a release, failing fast with a clear message if invalid.
- [Risk: `gh release create` fails if re-running `docker-release.yml` for an existing tag] → **Mitigation**: Check `gh release view "$TAG"` first; update notes (`gh release edit`) if the release already exists instead of failing the workflow.
- [Risk: GHA BuildKit cache size limits (`type=gha,mode=max`)] → **Mitigation**: GHCR/GHA automatically evicts old cache entries; `mode=max` caches intermediate SDK build layers for faster incremental releases and can be switched to `mode=min` if cache pressure occurs.
- [Risk: `ci.yml` `workflow_call` with `concurrency` could behave unexpectedly on branch vs tag refs] → **Mitigation**: Verify YAML syntax and trigger behavior on `dev` (and via `workflow_dispatch` on `ci.yml` / `docker-release.yml` dry inspection) during implementation.

## Migration Plan

1. Update `.github/workflows/ci.yml` (`workflow_call` support and safe `concurrency` rule).
2. Update `src/GitcgNetCord.MainApp/Dockerfile` (`APP_VERSION` build-arg and `--no-restore` / publish optimization) and verify `docker build` (if Docker is available locally) or `dotnet publish`.
3. Replace `.github/workflows/docker-release.yml` and delete `.github/workflows/gitcgvn-portainer-webhook.yml`.
4. Verify `ci.yml` still passes after pushing to `dev`, and test `workflow_dispatch` on `docker-release.yml` (if desired by maintainer) or inspect the registered workflow via `gh workflow list`.
5. Optional maintainer cleanup in GitHub Repository Settings: delete the retired `gitcgvn` environment and `PORTAINER_WEBHOOK_URL` secret.
