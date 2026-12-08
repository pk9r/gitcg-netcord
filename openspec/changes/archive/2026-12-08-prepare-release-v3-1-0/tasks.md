# Tasks

## 1. Documentation & Changelog Updates

- [x] 1.1 Update `docs/wiki/TCG-Match-Tracking.md` and `docs/wiki/TCG-Match-Tracking-vi.md` to document UID-keyed `TrackedMatches` preservation across account removal/re-linking and active-link authorization for stats toggles (verified via diff review).
- [x] 1.2 Update `CHANGELOG.md` to add `[3.1.0] - 2026-12-08` (coordinated `tracker-v1.1.0` release, Upgrade & Migration Notes for `20261207161114_UseGameUidForTrackedMatches`, `TrackedMatches` UID storage, shared-UID deduplication, and toggle authorization), keep `[Unreleased]` empty, and update footer compare links (verified via diff review).

## 2. Pre-Flight Verification

- [x] 2.1 Verify `dotnet ef migrations has-pending-model-changes --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`, then run `dotnet restore GitcgNetCord.slnx`, `dotnet build GitcgNetCord.slnx --configuration Release --no-restore`, and `dotnet test GitcgNetCord.slnx --configuration Release --no-build` with zero failures.
- [x] 2.2 Verify publish readiness for `GitcgNetCord.MainApp` (`3.1.0`) and `GitcgNetCord.MatchTracker` (`1.1.0`) via `dotnet publish ... -c Release -p:InformationalVersion=... /p:UseAppHost=false` into temporary scratch output and remove scratch output afterward.

## 3. PR Merge (`dev` -> `main`) & Tag Publication

- [x] 3.1 Commit documentation, `CHANGELOG.md`, and `openspec/changes/prepare-release-v3-1-0/` on `dev` (`docs(release): prepare v3.1.0 and tracker v1.1.0 releases`) and push `origin dev`.
- [x] 3.2 Open PR from `dev` to `main` (`gh pr create --base main --head dev`), wait for `.github/workflows/ci.yml` to pass, merge with a merge commit (`gh pr merge --merge`), and verify `.github/workflows/sync-wiki.yml` succeeds.
- [x] 3.3 Checkout `main`, pull `origin/main`, create and push annotated tag `tracker-v1.1.0` first and watch `.github/workflows/tracker-release.yml` succeed, then create and push annotated tag `release-v3.1.0` and watch `.github/workflows/docker-release.yml` succeed.
- [x] 3.4 Verify `gh release view tracker-v1.1.0` and `gh release view release-v3.1.0`, sync `origin/main` back into local `dev`, and archive `prepare-release-v3-1-0`.
