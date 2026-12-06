# Design

## Context

See `proposal.md` for why `v2.0.0` is being released now. Current repository state verified from git and configuration files:
- `origin/main` points to `release-v1.5.1` (`f8f4a79`), while `dev` contains `release-v1.6.0`, `release-v1.6.1`, and ~47 subsequent commits (`git merge-tree --write-tree origin/main dev` confirms a clean merge with zero conflicts).
- `.github/workflows/docker-release.yml` triggers on `release-v*` tags, calls `.github/workflows/ci.yml` (`verify`), builds `src/GitcgNetCord.MainApp/Dockerfile` (`linux/amd64`, passing `APP_VERSION` to `InformationalVersion`), pushes `:release-v2.0.0` and `:latest` to `ghcr.io/pk9r/gitcg-netcord`, and creates a GitHub Release via `gh release create --notes ... --generate-notes`.
- `README.md` currently lacks project overview/architecture, local Aspire setup, PostgreSQL/Redis/OpenBao prerequisites, EF Core CLI migration instructions, and release documentation. No `CHANGELOG.md` exists yet.
- Per project policy (`openspec/config.yaml`), runtime startup never executes `Database.Migrate()`; operators apply the 8 new EF Core migrations manually via `dotnet ef database update` without generating extra standalone migration script files in the repo.

## Goals / Non-Goals

**Goals:**
- Update `README.md` to accurately document the `v2.0.0` architecture (`.NET 11`, `.NET Aspire 17.0`, PostgreSQL `17.6` + EF Core `10.0`, Redis HybridCache, OpenBao secret loading, NetCord, SkiaSharp), local development/database migration commands, and tag-based release process.
- Create `CHANGELOG.md` following Keep a Changelog format with a detailed `[2.0.0]` release section (grouped into `Breaking Changes`, `Added`, `Changed`, `Fixed`, `Removed`) derived from `release-v1.6.1..HEAD`, plus summary entries for historical `release-v1.6.1` down to `release-v1.0.0`.
- Synchronize `dev` into `main` via PR using a merge commit so `release-v1.6.1` remains an ancestor of `main`, then create and push annotated tag `release-v2.0.0` and update the resulting GitHub Release with `v2.0.0` upgrade notes.

**Non-Goals:**
- Modifying C# application code, Discord slash commands, EF Core models/migrations, `Dockerfile`, or `.github/workflows/*.yml`.
- Creating SQL migration scripts or automating production deployment (Portainer webhook was intentionally retired).
- Committing local untracked `.claude/` workspace files.

## Decisions

### 1. Keep `CHANGELOG.md` formatted per Keep a Changelog with a `2.0.0` Breaking Changes section
- **Choice**: Author `CHANGELOG.md` at repository root using Keep a Changelog (`[Unreleased]`, `[2.0.0] - 2026-11-29`, and historical `1.x` tag sections `[1.6.1]` through `[1.0.0]` matching existing `release-v*` tags).
- **Rationale**: Gives human readers and operators a durable, version-indexed record of breaking changes (`.NET 11`, PostgreSQL + 8 EF Core migrations, OpenBao secrets, consolidated `/hoyolab`, `/server`, `/card-snapshot report` commands) that GitHub's `--generate-notes` commit list alone cannot communicate clearly.
- **Alternative considered**: Relying solely on GitHub's auto-generated release notes. Rejected because `--generate-notes` only lists PRs/commits and omits curated upgrade/migration guidance.

### 2. Update `README.md` around actual `AppHost.cs` and `Program.cs` contracts
- **Choice**: Keep existing sections (`Bots`, `Core Libraries & APIs`, `Support`, `License`, `AI Agent Environment & Skills Optimization`, `Versioning`) intact while expanding `Development` and `Architecture / Prerequisites` to reflect `src/AppHost/AppHost.cs` (`UseRemoteRedis`, `UseRemotePostgres`, PostgreSQL `17.6`, Redis), `OpenBao` environment variables (`OPENBAO_ADDR`/`OPENBAO_TOKEN` or `VAULT_*`), `dotnet ef database update` (never runtime migration), and the `release-v*` GHCR workflow.
- **Rationale**: Avoids breaking existing links/TOC anchors while making `README.md` self-contained for onboarding and `v2.0.0` deployment.
- **Alternative considered**: Rewriting `README.md` from scratch. Rejected to preserve existing community links, TOC emojis, and `optimize-agent-skills.ps1` instructions.

### 3. Merge `dev` -> `main` via Merge Commit before tagging `release-v2.0.0`
- **Choice**: Open a PR from `dev` to `main` and merge using a **merge commit** (not squash or rebase), then create annotated tag `release-v2.0.0` on `main`.
- **Rationale**: `release-v1.6.1` (`b135ce9`) sits on `dev`. A merge commit preserves `b135ce9` in `main`'s commit ancestry so `gh release create --generate-notes` accurately computes `release-v1.6.1...release-v2.0.0`, and `git merge-tree` confirms zero conflicts between `origin/main` and `dev`.
- **Alternative considered**: Tagging directly on `dev` (leaving `main` stale at `v1.5.1`) or squash-merging. Rejected because `main` would stay 60 commits behind or lose tag ancestry for automated release notes.

### 4. No standalone migration script artifacts
- **Choice**: Document the standard `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` step in `README.md`, `CHANGELOG.md`, and the GitHub Release upgrade notes without generating `.sql` migration script files in the repository.
- **Rationale**: Aligns directly with user preference and `openspec/config.yaml` database migration policy.

## Risks / Trade-offs

- [PR squash-merged accidentally on GitHub] -> Explicitly choose "Create a merge commit" (`gh pr merge --merge`) when merging PR `dev` -> `main`.
- [`ci.yml` does not run `docker build` before tagging] -> Run a local `Release` build/test (`dotnet test GitcgNetCord.slnx -c Release`) and optional `docker build` smoke check on `dev` before opening the PR, and monitor `docker-release.yml` via `gh run watch` after pushing `release-v2.0.0`.
- [Untracked `.claude/` directory committed by mistake] -> Stage only `README.md`, `CHANGELOG.md`, and OpenSpec files explicitly by path rather than `git add -A`.
- [Production DB missing 8 EF Core migrations on `v2.0.0` startup] -> Highlight mandatory `dotnet ef database update` and OpenBao env vars prominently at the top of `CHANGELOG.md` (`[2.0.0]`) and in the GitHub Release notes (`gh release edit release-v2.0.0`).

## Migration Plan

1. Commit `README.md` and `CHANGELOG.md` on `dev` after running `dotnet build` and `dotnet test` in `Release`.
2. Push `dev`, open PR `dev` -> `main`, wait for `CI` (`ci.yml`) to pass, and merge with `--merge`.
3. Checkout `main`, pull `origin/main`, create annotated tag `release-v2.0.0`, and push `origin release-v2.0.0`.
4. Wait for `docker-release.yml` (`verify` -> `build-and-push` -> `github-release`) to finish, verify the GHCR image tag (`ghcr.io/pk9r/gitcg-netcord:release-v2.0.0` and `:latest`), and edit the GitHub Release notes (`gh release edit`) to prepend the `v2.0.0` Breaking Changes & Upgrade Checklist.
5. Fast-forward/merge `origin/main` back into local `dev` so both branches align.
- **Rollback**: If `docker-release.yml` fails before publishing, fix on `dev`, re-merge to `main`, and move/recreate the tag; if a runtime regression is discovered after release, revert/fix forward in `v2.0.1` or re-point container deployment to `ghcr.io/pk9r/gitcg-netcord:release-v1.6.1` (and roll back EF migrations if needed).
