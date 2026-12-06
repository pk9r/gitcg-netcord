# Tasks

## 1. Documentation Updates (`README.md` & `CHANGELOG.md`)

- [x] 1.1 Update `README.md` while preserving existing TOC anchors, community links, `optimize-agent-skills.ps1` usage, and `Versioning` policy; add accurate project stack/prerequisites (`.NET 11`, `.NET Aspire 17.0`, PostgreSQL `17.6`, Redis distributed cache, OpenBao `OPENBAO_*`/`VAULT_*` configuration), EF Core CLI migration commands (`dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`), and the `release-v*` GHCR release workflow. Verify links, commands, and markdown formatting against `src/AppHost/AppHost.cs`, `src/GitcgNetCord.MainApp/Program.cs`, and `.github/workflows/docker-release.yml`.
- [x] 1.2 Create `CHANGELOG.md` at the repository root following Keep a Changelog format with `[Unreleased]`, `[2.0.0]` (grouped into `Breaking Changes`, `Added`, `Changed`, `Fixed`, `Removed` covering `release-v1.6.1..HEAD`, including `.NET 11`, PostgreSQL + 8 EF Core migrations, OpenBao secrets, and unified `/hoyolab`, `/server`, `/card-snapshot report` commands, without creating any migration script files), and summary sections for historical `1.x` release tags (`1.6.1` down to `1.0.0`). Verify all referenced tags, dates, and PR/commit highlights match `git tag` and `git log`.

## 2. Pre-Flight Verification

- [x] 2.1 Run and pass the full `GitcgNetCord.slnx` xUnit test suite in `Release` configuration using `run-tests` (`dotnet restore GitcgNetCord.slnx && dotnet build GitcgNetCord.slnx --configuration Release --no-restore && dotnet test GitcgNetCord.slnx --configuration Release --no-build`) and verify zero build errors or test failures.
- [x] 2.2 Verify `src/GitcgNetCord.MainApp/Dockerfile` builds cleanly with `--build-arg APP_VERSION=2.0.0` (if Docker daemon is running locally) or verify `dotnet publish ./src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj -c Release -p:InformationalVersion=2.0.0 /p:UseAppHost=false` succeeds with zero errors.

## 3. PR Merge (`dev` -> `main`) & `release-v2.0.0` Publication

- [x] 3.1 Stage only `README.md`, `CHANGELOG.md`, and OpenSpec change files (leaving untracked `.claude/` untouched), commit on `dev` using Conventional Commits (`docs(release): update README and add CHANGELOG for v2.0.0`), push `origin dev`, and confirm `git status` shows no unintended staged changes.
- [x] 3.2 Open a pull request from `dev` to `main` (`gh pr create --base main --head dev`), wait for `.github/workflows/ci.yml` (`build-and-test`) to pass on the PR, and merge using a **merge commit** (`gh pr merge --merge`) so `release-v1.6.1` remains in `main` ancestry.
- [x] 3.3 Checkout `main`, pull `origin/main`, create annotated tag `release-v2.0.0` (`git tag -a release-v2.0.0 -m "Release v2.0.0"`), push `origin release-v2.0.0`, and monitor `.github/workflows/docker-release.yml` via `gh run watch` until `verify`, `build-and-push`, and `github-release` all succeed.
- [x] 3.4 Verify `ghcr.io/pk9r/gitcg-netcord:release-v2.0.0` and `Release v2.0.0` exist (`gh release view release-v2.0.0`), prepend the `v2.0.0` Breaking Changes & Upgrade Checklist (including `dotnet ef database update` and OpenBao env vars) via `gh release edit release-v2.0.0`, and sync `origin/main` back into local `dev`.

## Workflow follow-up

- Archive the change via `/openspec-archive-change` once `Release v2.0.0` is published and verified, ensuring no temporary `.binlog` or scratch files remain.
