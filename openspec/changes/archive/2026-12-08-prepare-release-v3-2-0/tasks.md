# Tasks

## 1. Changelog Updates

- [x] 1.1 Update `CHANGELOG.md` to add `[3.2.0] - 2026-12-08` (Upgrade & Migration Notes for `20261208051914_UseGameUidForCardSnapshots`, UID-keyed `CardSnapshots` storage, non-active account snapshot/report support, shared-UID deduplication & credential fallback, and `/card-snapshot daily account:<uid>`), keep `[Unreleased]` empty, and update footer compare links (verified via diff review).

## 2. Pre-Flight Verification

- [x] 2.1 Verify `dotnet ef migrations has-pending-model-changes --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`, then run `dotnet restore GitcgNetCord.slnx`, `dotnet build GitcgNetCord.slnx --configuration Release --no-restore`, and `dotnet test GitcgNetCord.slnx --configuration Release --no-build` with zero failures.
- [x] 2.2 Verify publish readiness for `GitcgNetCord.MainApp` (`3.2.0`) via `dotnet publish src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj -c Release -p:InformationalVersion=3.2.0 /p:UseAppHost=false` into temporary scratch output and remove scratch output afterward.

## 3. PR Merge (`dev` -> `main`) & Tag Publication

- [x] 3.1 Commit `CHANGELOG.md` and `openspec/changes/prepare-release-v3-2-0/` on `dev` (`docs(release): prepare v3.2.0 release`) and push `origin dev`.
- [x] 3.2 Open PR from `dev` to `main` (`gh pr create --base main --head dev`), wait for `.github/workflows/ci.yml` to pass, merge with a merge commit (`gh pr merge --merge`), and verify `.github/workflows/sync-wiki.yml` succeeds.
- [x] 3.3 Checkout `main`, pull `origin/main`, create and push annotated tag `release-v3.2.0`, and watch `.github/workflows/docker-release.yml` succeed.
- [x] 3.4 Verify `gh release view release-v3.2.0`, sync `origin/main` back into local `dev`, and archive `prepare-release-v3-2-0`.
