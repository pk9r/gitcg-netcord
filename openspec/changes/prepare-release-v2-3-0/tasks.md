# Tasks

## 1. Pending `dev` Commits

- [x] 1.1 Stage and commit the completed `add-card-stats-image-rendering` changes explicitly by path on `dev` (`src/GitcgSharp.Shared/ImageCreators/CardStats/`, `src/GitcgSkia/Extensions/ServiceCollectionExtensions.cs`, `src/GitcgSkia/GitcgSkia.csproj`, `src/GitcgSkia/ImageCreators/CardStats/`, `src/GitcgNetCord.MainApp/Commands/Slash/CardSlashCommand.cs`, `src/GitcgNetCord.MainApp/Entities/Repositories/CardSnapshotService.cs`, `src/GitcgNetCord.MainApp/Enums/CardStatsOutputFormat.cs`, `src/GitcgNetCord.MainApp/Extensions/Extensions.cs`, `src/GitcgNetCord.MainApp/Models/CardStatsImageCreatorCollection.cs`, `tests/GitcgNetCord.MainApp.Tests/CardSlashCommandTests.cs`, `tests/GitcgNetCord.MainApp.Tests/CardSnapshotServiceTests.cs`, `tests/GitcgSkia.Tests/ChartsCardStatsRenderingTests.cs`, `tests/GitcgSkia.Tests/DashboardCardStatsRenderingTests.cs`, `docs/wiki/Card-Stats-and-Reports.md`, `docs/wiki/Card-Stats-and-Reports-vi.md`, `openspec/specs/card-daily-thread-report/spec.md`, `openspec/specs/card-periodic-stats/spec.md`, `openspec/specs/card-stats-image-rendering/`, and `openspec/changes/archive/2026-12-07-add-card-stats-image-rendering/`) with Conventional Commit message `feat(card): add SkiaSharp image rendering for /card stats`, keeping `.claude/` and `openspec/changes/prepare-release-v2-3-0/` excluded; verify via `git log -n 1 --stat` and `git status -s`.

## 2. Changelog Update

- [x] 2.1 Update `CHANGELOG.md` to keep `[Unreleased]` empty, add a `[2.3.0] - 2026-12-07` section (documenting `Added` for `/card` SkiaSharp `img-dashboard` and `img-charts` PNG rendering, `CardSnapshotService.GetSnapshotsInRangeAsync` interval/cumulative trend series, and `format` / clamped ranking options; `Changed` noting the default `/card` output shift from 3 embeds to `img-dashboard` PNG with `format: embed` preserved, bilingual `docs/wiki/Card-Stats-and-Reports*.md` updates, and no new EF Core migration beyond `v2.1.0`), and update the `[Unreleased]` (`release-v2.3.0...dev`) and `[2.3.0]` (`release-v2.2.0...release-v2.3.0`) footer compare links; verify all referenced items match `git log release-v2.2.0..HEAD`.

## 3. Pre-Flight Verification

- [x] 3.1 Check `aspire ps` (if an active AppHost is running, stop only `main` via `aspire resource main stop`), run the full `GitcgNetCord.slnx` restore, `Release` build, and xUnit test suite using `run-tests` (`dotnet restore GitcgNetCord.slnx; dotnet build GitcgNetCord.slnx --configuration Release --no-restore; dotnet test GitcgNetCord.slnx --configuration Release --no-build`) with zero errors or test failures, and restart `main` (`aspire resource main start`) if stopped.
- [x] 3.2 Verify container/publish readiness with version `2.3.0` (`docker build -f src/GitcgNetCord.MainApp/Dockerfile --build-arg APP_VERSION=2.3.0 .` if Docker daemon is available, or `dotnet publish ./src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj -c Release -p:InformationalVersion=2.3.0 /p:UseAppHost=false`) and verify zero errors and no lingering `.binlog` or temporary publish artifacts remain in tracked paths.

## 4. PR Merge (`dev` -> `main`) & `release-v2.3.0` Publication

- [ ] 4.1 Stage `CHANGELOG.md` and `openspec/changes/prepare-release-v2-3-0/` explicitly by path (keeping `.claude/` untracked), commit on `dev` (`docs(release): update CHANGELOG for v2.3.0`), push `origin dev`, and verify `git status -s` shows only untracked `.claude/`.
- [ ] 4.2 Open a pull request from `dev` to `main` (`gh pr create --base main --head dev`), wait for `.github/workflows/ci.yml` (`build-and-test`) to pass, merge using a **merge commit** (`gh pr merge --merge`) so `release-v2.2.0` stays in `main` ancestry, and verify `.github/workflows/sync-wiki.yml` succeeds on `main`.
- [ ] 4.3 Checkout `main`, pull `origin/main`, create annotated tag `release-v2.3.0` (`git tag -a release-v2.3.0 -m "Release v2.3.0"`), push `origin release-v2.3.0`, and watch `.github/workflows/docker-release.yml` via `gh run watch` until `verify`, `build-and-push`, and `github-release` all succeed.
- [ ] 4.4 Verify `ghcr.io/pk9r/gitcg-netcord:release-v2.3.0` and `Release v2.3.0` exist (`gh release view release-v2.3.0`), and sync `origin/main` back into local `dev` (`git checkout dev; git pull origin main`).

## Workflow follow-up

- Archive `prepare-release-v2-3-0` via `/openspec-archive-change` once `Release v2.3.0` is published and verified, ensuring no temporary `.binlog` or scratch files remain.
