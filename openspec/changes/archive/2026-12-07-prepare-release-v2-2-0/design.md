# Design

## Context

See [proposal.md](proposal.md) for why `v2.2.0` is being prepared now. Observed repository state on `dev`:
- `origin/main` is at `1622070` (`release-v2.1.1`).
- Local `dev` working tree holds:
  - Archived OpenSpec change `2026-12-07-prepare-release-v2-1-1` (and deleted pre-archive `openspec/changes/prepare-release-v2-1-1/`).
  - Archived OpenSpec change `2026-12-07-harden-update-emojis-and-docs` (`ApplicationEmojiCacheService`, `ApplicationEmojiExtensions`, `BotOperatorAuthorizationService`, `RequireDevRoleAttribute`, `/update-emojis` hardening, `README.md`, `docs/wiki/Self-Hosting-and-Deployment.md`, `openspec/specs/application-emoji-management/`, `ApplicationEmojiManagementTests`, and `[Unreleased]` entries in `CHANGELOG.md`).
  - Archived OpenSpec change `2026-12-07-enhance-tcg-track-stats` (`TrackedMatchService`, `TcgTrackSlashCommand` 4-embed stats, `CharacterAutocompleteProvider`, `MatchTypeAutocompleteProvider`, `Extensions.cs`, `docs/wiki/TCG-Match-Tracking.md`, `openspec/specs/tcg-match-tracking/spec.md`, `TcgTrackCommandsTests`, and `TrackedMatchAndDestinationTests`).
  - Untracked `.claude/` directory (local workspace configuration, excluded from git history).
- `.github/workflows/docker-release.yml` triggers on `release-v*` tags, calls `.github/workflows/ci.yml` (`verify`), builds `src/GitcgNetCord.MainApp/Dockerfile` (`linux/amd64`, passing `APP_VERSION=2.2.0` into `InformationalVersion`), pushes `:release-v2.2.0` and `:latest` to `ghcr.io/pk9r/gitcg-netcord`, and creates GitHub Release `Release v2.2.0`.
- Merging `dev` into `main` triggers `.github/workflows/sync-wiki.yml` for changes under `docs/wiki/**`.

## Goals / Non-Goals

**Goals:**
- Synchronize `docs/wiki/TCG-Match-Tracking-vi.md` with the English guide before merging to `main`.
- Commit all pending `dev` changes in clean Conventional Commits grouped by feature/release while leaving `.claude/` untracked.
- Update `CHANGELOG.md` for `[2.2.0] - 2026-12-07` and update comparison links, keeping `[Unreleased]` empty.
- Verify full `GitcgNetCord.slnx` build and xUnit test suite in `Release` configuration plus `dotnet publish` / container readiness with version `2.2.0`.
- Merge `dev` into `main` via PR merge commit, tag and push `release-v2.2.0`, verify `docker-release.yml` and `sync-wiki.yml`, and sync `origin/main` back into local `dev`.

**Non-Goals:**
- Modifying C# runtime application logic, EF Core models/migrations, `Dockerfile`, or `.github/workflows/*.yml`.
- Committing local `.claude/` files.

## Decisions

### 1. Ship as minor release `2.2.0` (`release-v2.2.0`)
- **Choice**: Release as `2.2.0` (`release-v2.2.0`), updating `:latest`.
- **Rationale**: Includes new user-facing capabilities since `v2.1.1`: expanded 4-embed `/tcg-track stats` analytics with `character` / `min_games` / `match_type` autocomplete filters, plus `BotOperatorAuthorizationService` and hardened `/update-emojis` emoji caching, with no breaking changes or new EF Core migrations.
- **Alternative considered**: `v2.1.2` patch bump. Rejected because `/tcg-track stats` adds new slash command parameters, autocomplete providers, and multi-embed analytics.

### 2. Group pending `dev` changes into clean Conventional Commits before tagging
- **Choice**: Stage files explicitly by path into focused commits (`chore(openspec)` + `fix(emojis)` / `feat(tcg-track)` / `docs(release)`), carefully handling `Extensions.cs` (which includes both `harden-update-emojis-and-docs` and `enhance-tcg-track-stats` registrations) and leaving `.claude/` untracked.
- **Rationale**: Keeps `git log` and GitHub generated release notes accurate while keeping local `.claude/` excluded.

### 3. Merge `dev` -> `main` with `--merge` before tagging `release-v2.2.0`
- **Choice**: Open PR `dev` -> `main`, wait for `ci.yml` (`build-and-test`) to pass, merge using a merge commit (`gh pr merge --merge`), then create and push annotated tag `release-v2.2.0` on `main`.
- **Rationale**: Preserves `release-v2.1.1` ancestry on `main` for generated release notes and triggers `sync-wiki.yml` on `main`.

## Risks / Trade-offs

- [Active Aspire AppHost `main` resource locks build outputs during `Release` verification] → Check `aspire ps` before building/testing; stop only `main` (`aspire resource main stop`), run verification, and restart `main` (`aspire resource main start`) afterward.
- [Untracked `.claude/` accidentally committed] → Stage files explicitly by path rather than `git add -A`.
- [Shared `Extensions.cs` spans two pending changes] → Stage and verify the diff of `Extensions.cs` cleanly during the feature commits before pushing `dev`.

## Migration Plan

1. Sync `docs/wiki/TCG-Match-Tracking-vi.md` and commit pending `dev` changes cleanly (`prepare-release-v2-1-1` archive, `harden-update-emojis-and-docs`, `enhance-tcg-track-stats`).
2. Update `CHANGELOG.md` for `[2.2.0]` and update compare links.
3. Run full `Release` verification on `GitcgNetCord.slnx` and publish check for `2.2.0`, commit release prep, and push `origin dev`.
4. Open PR `dev` -> `main`, wait for CI, merge with `--merge`, and verify `sync-wiki.yml`.
5. Tag `release-v2.2.0` on `main`, push tag, monitor `docker-release.yml`, verify `Release v2.2.0` + GHCR image, and sync `origin/main` back into `dev`.
- **Rollback**: If `docker-release.yml` fails before publishing, fix on `dev`, re-merge, and recreate `release-v2.2.0`; if a runtime regression appears post-release, roll container tag back to `ghcr.io/pk9r/gitcg-netcord:release-v2.1.1`.
