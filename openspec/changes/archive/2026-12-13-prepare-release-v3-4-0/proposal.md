# Proposal

## Why

Since `release-v3.3.0`, `dev` has landed four merged pull requests: PR #55 (`feat/separate-internal-api`), PR #56 (`fix/blazor-web-js-publish`), PR #59 (`test/skia-image-preview`), and PR #63 (`feat-issue-61-match-tracker-reports`). Because these changes add user-facing `/tcg-track` and `MatchTracker` Skia reporting features, restore Blazor static web assets in the published `MainApp` container, and extract `GitcgNetCord.InternalApi` out of `MainApp` into its own standalone service, all three container services need a coordinated release (`release-v3.4.0`, `tracker-v1.2.0`, and `internal-api-v1.0.0`).

## What Changes

- Update `CHANGELOG.md` to keep `[Unreleased]` empty, add `[3.4.0] - 2026-12-13` (documenting Upgrade & Migration Notes for zero new EF Core migrations and the extraction of `POST /api/reports/daily/trigger` from `MainApp` into standalone `GitcgNetCord.InternalApi`, alongside `improve-match-tracker-reports`, `separate-internal-api`, `fix-blazor-web-js-publish`, and `skia-image-preview`), and update footer compare links.
- Run full `Release` pre-flight verification across `GitcgNetCord.slnx` (`dotnet ef migrations has-pending-model-changes`, `dotnet restore`, `dotnet build`, `dotnet test`, and `dotnet publish` readiness checks for `MainApp` `3.4.0`, `MatchTracker` `1.2.0`, and `InternalApi` `1.0.0`).
- Merge `release/v3.4.0` -> `dev` via pull request, then promote `dev` -> `main` via PR merge commit (preserving ancestry and triggering `.github/workflows/sync-wiki.yml` for `docs/wiki/` updates).
- Create and push annotated tags `release-v3.4.0`, `tracker-v1.2.0`, and `internal-api-v1.0.0` on `main`, monitor `.github/workflows/docker-release.yml`, `.github/workflows/tracker-release.yml`, and `.github/workflows/internal-api-release.yml`, verify all three GitHub Releases, and sync `origin/main` back into `dev`.

## Capabilities

### New Capabilities
*(None — `prepare-release-v3-4-0` is a release-preparation change with `skip_specs: true`; functional specs were synced by PR #55, PR #56, PR #59, and PR #63.)*

### Modified Capabilities
*(None)*

## Impact

- **Infrastructure & Deployment**: Zero new database tables or EF Core migrations (`src/GitcgNetCord.MainApp/Migrations/` is unchanged). Self-hosted deployments that call `POST /api/reports/daily/trigger` must add the `GitcgNetCord.InternalApi` service (`ghcr.io/pk9r/gitcg-netcord-internal-api:internal-api-v1.0.0`) on an internal-only network (`127.0.0.1` / private Docker network) because `MainApp` `v3.4.0` no longer hosts that endpoint; `MatchTracker` (`tracker-v1.2.0`) now includes `GitcgSkia` and `GitcgSharp.Shared` native rendering dependencies.
- **Documentation**: Updates `CHANGELOG.md` (`docs/wiki/Self-Hosting-and-Deployment.md`, `docs/wiki/TCG-Match-Tracking.md`, and `docs/wiki/TCG-Match-Tracking-vi.md` are already updated on `dev` and sync to GitHub Wiki on merge to `main`).
- **Git & GitHub Releases**: Promotes `release/v3.4.0` -> `dev` -> `main` (excluding open PR #60) and publishes `release-v3.4.0` (`ghcr.io/pk9r/gitcg-netcord:release-v3.4.0` + `:latest`), `tracker-v1.2.0` (`ghcr.io/pk9r/gitcg-netcord-tracker:tracker-v1.2.0` + `:latest`), and `internal-api-v1.0.0` (`ghcr.io/pk9r/gitcg-netcord-internal-api:internal-api-v1.0.0` + `:latest`).
