# Tasks

## 1. Finalize Pending `dev` Changes & Workspace Hygiene

- [x] 1.1 Sync `openspec/changes/add-tcg-match-tracking/specs/tcg-match-tracking/spec.md` to `openspec/specs/tcg-match-tracking/spec.md` and archive `add-tcg-match-tracking` via `/openspec-archive-change`, verifying `openspec list --json` shows no pending `add-tcg-match-tracking` change and `openspec list --specs` includes `tcg-match-tracking`.
- [x] 1.2 Remove the stray empty `src/GitcgNetCord.MainApp/libman.json` file (verifying no project file references it) and commit the pending `dev` changes (`add-openbao-approle-auth`, `add-docker-deployment-docs`, `enable-production-docker-healthchecks`, `add-aci-setup-guide`, and `add-tcg-match-tracking` + `openspec/specs/`) in clean Conventional Commits while leaving `.claude/` untracked; verify `git status` shows only `.claude/` and `prepare-release-v2-1-0` uncommitted.

## 2. Documentation Updates (`README.md` & `CHANGELOG.md`)

- [x] 2.1 Update `README.md` to add the `/tcg-track` slash command group (`enable`, `disable`, `subscribe`, `unsubscribe`, `destinations`, `stats`, `history`) under `Key Slash Commands` and add `OPENBAO_ROLE_ID` (`VAULT_ROLE_ID`), `OPENBAO_SECRET_ID` (`VAULT_SECRET_ID`), and `OPENBAO_APPROLE_MOUNT` (`VAULT_APPROLE_MOUNT`) to the OpenBao table; verify against `src/GitcgNetCord.MainApp/Commands/Slash/TcgTrackSlashCommand.cs` and `src/GitcgNetCord.MainApp/Configuration/OpenBaoConfigurationExtensions.cs`.
- [x] 2.2 Update `CHANGELOG.md` to keep `[Unreleased]` empty and add `[2.1.0]` (grouped into `Added`, `Changed`, `Fixed`, plus an **Upgrade & Migration Notes** callout documenting `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` for `20261206125324_AddTcgMatchTracking` and optional OpenBao AppRole auth) covering all changes since `release-v2.0.0`; verify all referenced commands, files, and migrations match `git log release-v2.0.0..HEAD`.

## 3. Pre-Flight Verification

- [x] 3.1 Check `aspire ps` (if an active AppHost is running, stop only `main` via `aspire resource main stop`), then run and pass the full `GitcgNetCord.slnx` xUnit test suite in `Release` configuration using `run-tests` (`dotnet restore GitcgNetCord.slnx; dotnet build GitcgNetCord.slnx --configuration Release --no-restore; dotnet test GitcgNetCord.slnx --configuration Release --no-build`) with zero build errors or test failures, and restart `main` (`aspire resource main start`) if stopped.
- [x] 3.2 Verify container publish readiness by running `docker build -f src/GitcgNetCord.MainApp/Dockerfile --build-arg APP_VERSION=2.1.0 .` (if Docker daemon is available) or `dotnet publish ./src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj -c Release -p:InformationalVersion=2.1.0 /p:UseAppHost=false` and confirming zero errors and no lingering `.binlog` files.

## 4. PR Merge (`dev` -> `main`) & `release-v2.1.0` Publication

- [ ] 4.1 Stage `README.md`, `CHANGELOG.md`, and `openspec/changes/prepare-release-v2-1-0/` explicitly by path (keeping `.claude/` untracked), commit on `dev` (`docs(release): update README and CHANGELOG for v2.1.0`), push `origin dev`, and verify `git status` shows no unintended staged changes.
- [ ] 4.2 Open a pull request from `dev` to `main` (`gh pr create --base main --head dev`), wait for `.github/workflows/ci.yml` (`build-and-test`) to pass, merge using a **merge commit** (`gh pr merge --merge`) so `release-v2.0.0` stays in `main` ancestry, and verify `.github/workflows/sync-wiki.yml` succeeds on `main`.
- [ ] 4.3 Checkout `main`, pull `origin/main`, create annotated tag `release-v2.1.0` (`git tag -a release-v2.1.0 -m "Release v2.1.0"`), push `origin release-v2.1.0`, and watch `.github/workflows/docker-release.yml` via `gh run watch` until `verify`, `build-and-push`, and `github-release` all succeed.
- [ ] 4.4 Verify `ghcr.io/pk9r/gitcg-netcord:release-v2.1.0` and `Release v2.1.0` exist (`gh release view release-v2.1.0`), prepend the `v2.1.0` Upgrade & Migration Checklist (`dotnet ef database update` for `AddTcgMatchTracking` + optional OpenBao AppRole vars) via `gh release edit release-v2.1.0`, and sync `origin/main` back into local `dev`.

## Workflow follow-up

- Archive `prepare-release-v2-1-0` via `/openspec-archive-change` once `Release v2.1.0` is published and verified, ensuring no temporary `.binlog` or scratch files remain.
