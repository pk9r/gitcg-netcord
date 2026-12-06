# Tasks

## 1. Finalize Pending `dev` Changes & Workspace Hygiene

- [x] 1.1 Stage and commit the archived `prepare-release-v2-1-0` relocation and `update-wiki-docs-v2-1` documentation updates (`docs/wiki/**` and `openspec/changes/archive/2026-12-07-update-wiki-docs-v2-1/`) explicitly by path on `dev` (`docs(wiki): add v2.1 feature guides and restructure bilingual wiki`), keeping `.claude/` untracked; verify via `git log -n 1 --stat`.
- [x] 1.2 Stage and commit the completed `allow-daily-report-thread-tcg-track` changes (`src/GitcgNetCord.MainApp/Commands/Slash/TcgTrackSlashCommand.cs`, `tests/GitcgNetCord.MainApp.Tests/TcgTrackCommandsTests.cs`, `docs/wiki/TCG-Match-Tracking*.md`, `openspec/specs/tcg-match-tracking/spec.md`, and `openspec/changes/archive/2026-12-07-allow-daily-report-thread-tcg-track/`) explicitly by path on `dev` (`fix(tcg-track): allow daily-report subscribers in bot-created threads`); verify `git status -s` shows only untracked `.claude/` and `openspec/changes/prepare-release-v2-1-1/`.

## 2. Changelog Update

- [x] 2.1 Update `CHANGELOG.md` to keep `[Unreleased]` empty, add a `[2.1.1] - 2026-12-07` section (grouped into `Fixed` for `/tcg-track` thread subscription authorization in bot-created daily report threads and `Changed` for bilingual player wiki documentation updates, noting no new EF Core migration beyond `v2.1.0`), and update the `[Unreleased]` and `[2.1.1]` footer compare links; verify all referenced changes match `git log release-v2.1.0..HEAD`.

## 3. Pre-Flight Verification

- [x] 3.1 Check `aspire ps` (if an active AppHost is running, stop only `main` via `aspire resource main stop`), run the full `GitcgNetCord.slnx` build and xUnit test suite in `Release` configuration using `run-tests` (`dotnet restore GitcgNetCord.slnx; dotnet build GitcgNetCord.slnx --configuration Release --no-restore; dotnet test GitcgNetCord.slnx --configuration Release --no-build`) with zero errors or test failures, and restart `main` (`aspire resource main start`) if stopped.
- [x] 3.2 Verify container/publish readiness with version `2.1.1` (`docker build -f src/GitcgNetCord.MainApp/Dockerfile --build-arg APP_VERSION=2.1.1 .` if Docker daemon is available, or `dotnet publish ./src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj -c Release -p:InformationalVersion=2.1.1 /p:UseAppHost=false`) and verify zero errors and no lingering `.binlog` files.

## 4. PR Merge (`dev` -> `main`) & `release-v2.1.1` Publication

- [x] 4.1 Stage `CHANGELOG.md` and `openspec/changes/prepare-release-v2-1-1/` explicitly by path (keeping `.claude/` untracked), commit on `dev` (`docs(release): update CHANGELOG for v2.1.1`), push `origin dev`, and verify `git status -s` shows no unintended staged changes.
- [x] 4.2 Open a pull request from `dev` to `main` (`gh pr create --base main --head dev`), wait for `.github/workflows/ci.yml` (`build-and-test`) to pass, merge using a **merge commit** (`gh pr merge --merge`) so `release-v2.1.0` stays in `main` ancestry, and verify `.github/workflows/sync-wiki.yml` succeeds on `main`.
- [x] 4.3 Checkout `main`, pull `origin/main`, create annotated tag `release-v2.1.1` (`git tag -a release-v2.1.1 -m "Release v2.1.1"`), push `origin release-v2.1.1`, and watch `.github/workflows/docker-release.yml` via `gh run watch` until `verify`, `build-and-push`, and `github-release` all succeed.
- [x] 4.4 Verify `ghcr.io/pk9r/gitcg-netcord:release-v2.1.1` and `Release v2.1.1` exist (`gh release view release-v2.1.1`), and sync `origin/main` back into local `dev`.

## Workflow follow-up

- Archive `prepare-release-v2-1-1` via `/openspec-archive-change` once `Release v2.1.1` is published and verified, ensuring no temporary `.binlog` or scratch files remain.
