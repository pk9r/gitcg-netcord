# Tasks

## 1. Documentation & Changelog Updates

- [x] 1.1 Update `README.md` to document `/dashboard`, `/server match-channel add|remove|list`, `GitcgNetCord.MatchTracker` (`ghcr.io/pk9r/gitcg-netcord-tracker` and `tracker-v*` release pipeline), and EF Core 11 / Aspire 17.0.1 alignment.
- [x] 1.2 Update `docs/wiki/Self-Hosting-and-Deployment.md` to document deploying both `bot` (`ghcr.io/pk9r/gitcg-netcord`) and `match-tracker` (`ghcr.io/pk9r/gitcg-netcord-tracker`) containers, their shared/per-service environment variables, healthcheck expectations, and `v3.0.0` upgrade notes.
- [x] 1.3 Update `CHANGELOG.md` to add `[3.0.0] - 2026-12-07` (Breaking/Infrastructure Changes, Upgrade & Migration Notes including `20261207120820_AddDirectMatchTrackingChannels`, Added `/dashboard`, `GitcgNetCord.MatchTracker` `tracker-v1.0.0`, `/server match-channel`, Changed Aspire `17.0.1` / EF Core `11.0.0`), keep `[Unreleased]` empty, and update compare links.

## 2. Pre-Flight Verification

- [x] 2.1 Check `aspire ps` (stop `main` / `match-tracker` resources if active to avoid file locks, and restart after verification), verify `dotnet ef migrations has-pending-model-changes --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`, and run full solution `dotnet restore GitcgNetCord.slnx`, `dotnet build GitcgNetCord.slnx --configuration Release --no-restore`, and `dotnet test GitcgNetCord.slnx --configuration Release --no-build`.
- [x] 2.2 Verify container/publish readiness for both `MainApp` (`3.0.0`) and `MatchTracker` (`1.0.0`) via Docker build (if daemon available) or `dotnet publish ... -c Release -p:InformationalVersion=... /p:UseAppHost=false`, ensuring zero errors and no lingering scratch/binlog files.

## 3. PR Merge (`dev` -> `main`) & Tag Publication

- [ ] 3.1 Commit documentation, `CHANGELOG.md`, and `openspec/changes/prepare-release-v3-0-0/` on `dev` (`docs(release): prepare v3.0.0 and tracker v1.0.0 releases`) and push `origin dev`.
- [ ] 3.2 Open PR from `dev` to `main` (`gh pr create --base main --head dev`), wait for `.github/workflows/ci.yml` to pass, merge with a merge commit (`gh pr merge --merge`), and verify `.github/workflows/sync-wiki.yml` succeeds.
- [ ] 3.3 Checkout `main`, pull `origin/main`, create and push annotated tag `tracker-v1.0.0` first and watch `.github/workflows/tracker-release.yml` succeed, then create and push annotated tag `release-v3.0.0` and watch `.github/workflows/docker-release.yml` succeed (so `Release v3.0.0` is GitHub's latest release).
- [ ] 3.4 Verify `gh release view tracker-v1.0.0` and `gh release view release-v3.0.0`, sync `origin/main` back into local `dev`, and archive `prepare-release-v3-0-0`.
