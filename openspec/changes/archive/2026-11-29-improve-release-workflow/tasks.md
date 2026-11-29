# Tasks

## 1. Update Reusable CI Workflow & Dockerfile

- [x] 1.1 Update `.github/workflows/ci.yml` to add a `workflow_call` trigger with an optional `ref` string input passed to `actions/checkout@v7`, and adjust `concurrency` (`group: ci-${{ github.event_name == 'workflow_call' && github.run_id || github.ref }}`, `cancel-in-progress: ${{ github.event_name != 'workflow_call' }}`) so caller workflows are never self-canceled; verify valid YAML syntax and that existing `push`/`pull_request`/`workflow_dispatch` behavior is preserved.
- [x] 1.2 Update `src/GitcgNetCord.MainApp/Dockerfile` to pass `--no-restore` to `dotnet build` and `dotnet publish`, and accept an optional `ARG APP_VERSION` in the `build`/`publish` stages passing `-p:InformationalVersion="$APP_VERSION"` only when non-empty; verify with `docker build` (if Docker daemon is available) or `dotnet publish ./src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj -c Release /p:UseAppHost=false` both with and without `InformationalVersion`.

## 2. Modernize Release Workflow & Remove Obsolete Webhook

- [x] 2.1 Rewrite `.github/workflows/docker-release.yml` with `push.tags: ['release-v*']` and `workflow_dispatch` (`tag` input), non-canceling `concurrency` (`group: release-${{ github.ref }}`, `cancel-in-progress: false`), a `verify` job calling `./.github/workflows/ci.yml`, a `build-and-push` job using Node 24-compatible actions (`actions/checkout@v7`, `docker/setup-buildx-action@v4`, `docker/login-action@v4`, `docker/metadata-action@v6`, `docker/build-push-action@v7`) targeting `platforms: linux/amd64` with `type=gha` BuildKit cache, prerelease-aware `:latest` tagging, OCI labels, and `APP_VERSION` build-arg, plus a `github-release` job (`permissions: contents: write`) using `gh release` to create/update the GitHub Release with `--generate-notes` and image digest; verify YAML validity, job dependencies, and tag resolution logic.
- [x] 2.2 Remove `.github/workflows/gitcgvn-portainer-webhook.yml` and verify via `git status` and `git grep -i portainer .github/` that no workflow references remain.

## 3. Verification

- [x] 3.1 Run and pass all xUnit tests in `GitcgNetCord.slnx` using `run-tests` (`dotnet test GitcgNetCord.slnx --configuration Release`) and confirm all test suites pass with zero failures.
- [x] 3.2 Run `openspec validate improve-release-workflow` to confirm all OpenSpec change artifacts pass validation, and verify workflow registration/CI execution on GitHub via `gh workflow list` / `gh run watch` if pushed.

## Workflow follow-up

- Optionally remove the retired `gitcgvn` environment and `PORTAINER_WEBHOOK_URL` secret in GitHub Repository Settings.
- Archive the change via `/openspec-archive-change` once verification is complete.
