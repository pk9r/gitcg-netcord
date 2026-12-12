# Tasks

## 1. Changelog Updates

- [x] 1.1 Update `CHANGELOG.md` to add `[3.4.0] - 2026-12-13` (Upgrade & Migration Notes for zero new EF Core migrations and moving `POST /api/reports/daily/trigger` from `MainApp` to standalone `GitcgNetCord.InternalApi` `internal-api-v1.0.0`, interactive `/tcg-track stats` + Skia match-card & overview notifications `improve-match-tracker-reports` / `tracker-v1.2.0`, `InternalApi` service extraction `separate-internal-api`, Blazor static asset publish fix `fix-blazor-web-js-publish`, and `GitcgSkia.Preview` + visual tests `skia-image-preview`), keep `[Unreleased]` empty, update footer compare links (`[Unreleased]`, `[3.4.0]`), and verify links and Markdown formatting.

## 2. Pre-Flight Verification

- [x] 2.1 Verify zero pending EF Core model changes via `dotnet ef migrations has-pending-model-changes --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`, then run `dotnet restore GitcgNetCord.slnx`, `dotnet build GitcgNetCord.slnx --configuration Release --no-restore`, and `dotnet test GitcgNetCord.slnx --configuration Release --no-build` and confirm all unit and Skia visual tests pass.
- [x] 2.2 Verify publish readiness for all three services (`GitcgNetCord.MainApp` `3.4.0`, `GitcgNetCord.MatchTracker` `1.2.0`, and `GitcgNetCord.InternalApi` `1.0.0`) via `dotnet publish ... -c Release -p:InformationalVersion=<version> /p:UseAppHost=false` into temporary scratch directories, confirm `wwwroot/_framework/blazor.web.js` (`MainApp`) and `GitcgSkia.dll` (`MatchTracker`) are emitted, and remove the scratch directories afterward.

## 3. Two-Hop PR Promotion (`release/v3.4.0` -> `dev` -> `main`)

- [ ] 3.1 Commit `CHANGELOG.md` and `openspec/changes/prepare-release-v3-4-0/` on `release/v3.4.0` (`docs(release): prepare v3.4.0 release`), push `origin release/v3.4.0`, open PR to `dev` (`gh pr create --base dev --head release/v3.4.0`), wait for `.github/workflows/ci.yml` and `CodeFactor` to pass, and merge via `gh pr merge --merge`.
- [ ] 3.2 Update local `dev` from `origin/dev`, open PR from `dev` to `main` (`gh pr create --base main --head dev`), wait for `.github/workflows/ci.yml` to pass, merge with a merge commit (`gh pr merge --merge`), and verify `.github/workflows/sync-wiki.yml` succeeds on `main`.

## 4. Tag Publication & Post-Release Sync

- [ ] 4.1 Checkout `main`, pull `origin/main`, create and push annotated tags `release-v3.4.0`, `tracker-v1.2.0`, and `internal-api-v1.0.0`, and watch `.github/workflows/docker-release.yml`, `.github/workflows/tracker-release.yml`, and `.github/workflows/internal-api-release.yml` succeed.
- [ ] 4.2 Verify all three GitHub Releases (`gh release view release-v3.4.0`, `gh release view tracker-v1.2.0`, `gh release view internal-api-v1.0.0`) and sync `origin/main` back into `dev` cleanly (`git log --oneline -n 5 origin/main origin/dev`).

## Workflow follow-up

- Archive `prepare-release-v3-4-0` on `dev` (or via final cleanup commit) once all release tasks and GitHub Releases are verified.
- Verify the archived change with `openspec list --json` and `openspec validate --specs --json`.
