# Tasks

## 1. Documentation Sync & Pending `dev` Commits

- [x] 1.1 Update `docs/wiki/TCG-Match-Tracking-vi.md` to mirror the new `/tcg-track stats` parameters (`match_type` autocomplete, `character`, `min_games`) and 4-embed structure from `docs/wiki/TCG-Match-Tracking.md`, and verify the parameter table and examples match `TcgTrackSlashCommand.StatsAsync`.
- [x] 1.2 Stage and commit the archived `prepare-release-v2-1-1` relocation (`openspec/changes/prepare-release-v2-1-1/` deletion and `openspec/changes/archive/2026-12-07-prepare-release-v2-1-1/`) and the completed `harden-update-emojis-and-docs` changes (`ApplicationEmojiCacheService`, `ApplicationEmojiExtensions`, `BotOperatorAuthorizationService`, `RequireDevRoleAttribute`, `/update-emojis` hardening, `HoyolabCardRoleService`, `HoyolabSharedUtils`, `README.md`, `docs/wiki/Self-Hosting-and-Deployment.md`, `openspec/specs/application-emoji-management/`, `openspec/changes/archive/2026-12-07-harden-update-emojis-and-docs/`, `ApplicationEmojiManagementTests`, and emoji-related updates) explicitly by path on `dev`, keeping `.claude/` untracked; verify via `git log -n 1 --stat`.
- [x] 1.3 Stage and commit the completed `enhance-tcg-track-stats` changes (`TrackedMatchService.cs`, `TcgTrackSlashCommand.cs`, `CharacterAutocompleteProvider.cs`, `MatchTypeAutocompleteProvider.cs`, `Extensions.cs`, `docs/wiki/TCG-Match-Tracking*.md`, `openspec/specs/tcg-match-tracking/spec.md`, `openspec/changes/archive/2026-12-07-enhance-tcg-track-stats/`, `TcgTrackCommandsTests.cs`, and `TrackedMatchAndDestinationTests.cs`) explicitly by path on `dev` (`feat(tcg-track): expand /tcg-track stats into 4-embed analytics`); verify `git status -s` shows only `CHANGELOG.md` (if deferred to section 2), untracked `.claude/`, and `openspec/changes/prepare-release-v2-2-0/`.

## 2. Changelog Update

- [x] 2.1 Update `CHANGELOG.md` to keep `[Unreleased]` empty, add a `[2.2.0] - 2026-12-07` section (grouped into `Added` for 4-embed `/tcg-track stats` analytics + `character`/`min_games`/`match_type` autocomplete, `Changed` for operator authorization & bilingual wiki docs, and `Fixed` for `/update-emojis` cache invalidation & rate-limit hardening, noting no new EF Core migration beyond `v2.1.0`), and update the `[Unreleased]` and `[2.2.0]` footer compare links; verify all referenced changes match `git log release-v2.1.1..HEAD` and current working tree additions.

## 3. Pre-Flight Verification

- [x] 3.1 Check `aspire ps` (if an active AppHost is running, stop only `main` via `aspire resource main stop`), run the full `GitcgNetCord.slnx` build and xUnit test suite in `Release` configuration using `run-tests` (`dotnet restore GitcgNetCord.slnx; dotnet build GitcgNetCord.slnx --configuration Release --no-restore; dotnet test GitcgNetCord.slnx --configuration Release --no-build`) with zero errors or test failures, and restart `main` (`aspire resource main start`) if stopped.
- [x] 3.2 Verify container/publish readiness with version `2.2.0` (`docker build -f src/GitcgNetCord.MainApp/Dockerfile --build-arg APP_VERSION=2.2.0 .` if Docker daemon is available, or `dotnet publish ./src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj -c Release -p:InformationalVersion=2.2.0 /p:UseAppHost=false`) and verify zero errors and no lingering `.binlog` files.

## 4. PR Merge (`dev` -> `main`) & `release-v2.2.0` Publication

- [ ] 4.1 Stage `CHANGELOG.md` and `openspec/changes/prepare-release-v2-2-0/` explicitly by path (keeping `.claude/` untracked), commit on `dev` (`docs(release): update CHANGELOG for v2.2.0`), push `origin dev`, and verify `git status -s` shows no unintended staged changes.
- [ ] 4.2 Open a pull request from `dev` to `main` (`gh pr create --base main --head dev`), wait for `.github/workflows/ci.yml` (`build-and-test`) to pass, merge using a **merge commit** (`gh pr merge --merge`) so `release-v2.1.1` stays in `main` ancestry, and verify `.github/workflows/sync-wiki.yml` succeeds on `main`.
- [ ] 4.3 Checkout `main`, pull `origin/main`, create annotated tag `release-v2.2.0` (`git tag -a release-v2.2.0 -m "Release v2.2.0"`), push `origin release-v2.2.0`, and watch `.github/workflows/docker-release.yml` via `gh run watch` until `verify`, `build-and-push`, and `github-release` all succeed.
- [ ] 4.4 Verify `ghcr.io/pk9r/gitcg-netcord:release-v2.2.0` and `Release v2.2.0` exist (`gh release view release-v2.2.0`), and sync `origin/main` back into local `dev`.

## Workflow follow-up

- Archive `prepare-release-v2-2-0` via `/openspec-archive-change` once `Release v2.2.0` is published and verified, ensuring no temporary `.binlog` or scratch files remain.
