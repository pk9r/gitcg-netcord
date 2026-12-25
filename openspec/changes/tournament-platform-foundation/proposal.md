## Why

Organizing competitive Genius Invokation TCG tournaments requires dedicated Discord match operations, Battlefy bracket ingestion, live commentator screen sharing, and OBS broadcast overlays — each season often adopting different rulesets and visual themes. Putting tournament runtime state and rapid event-specific changes inside `MainApp` risks destabilizing the main Discord bot and tangling `AppDbContext` with seasonal schemas.

This proposal establishes a standalone, optional **`GitcgNetCord.Tournament`** foundation service on `dev`/`main` (reusing shared libraries like `GitcgSkia`, `HoyolabHttpClient`, `GitcgSharp.Shared`, and `ServiceDefaults`), paired with a dedicated release workflow so each individual tournament can branch into `tournament/<slug>` cleanly.

Tracking issue: #101.

## What Changes

- Add a standalone .NET 11 web + Discord Gateway service **`src/GitcgNetCord.Tournament`** with its **own Discord bot token** and its **own Blazor Interactive Server web UI** (Fluent UI 5.1, port 8080 behind HAProxy with `/_blazor` WebSocket forwarding). Leaves `MainApp` (and its `hoyolab-web-auth` rate limiter) and `InternalApi` untouched.
- Add a separate EF Core **`TournamentDbContext`** targeting a dedicated PostgreSQL database (`gitcg_tournament_db`, separate connection string, separate migrations via `dotnet ef` CLI only — never runtime migrations). No cross-database foreign keys to `AppDbContext`; store scalar identifiers (`DiscordUserId`, `GuildId`, `GenshinUid`, `Region`, cached display names).
- Reuse the existing **Redis** resource with key prefix **`gitcg:tournament:*`** for web access tokens (TTL), live overlay/round state, pub-sub synchronization between Bot and Web, and Battlefy read cache.
- Make the service **optional / feature-flagged** in `src/AppHost/AppHost.cs` so local and production environments without tournament credentials/DB continue running `MainApp`, `MatchTracker`, and `InternalApi` normally.
- Add multi-stage tournament data model (`1 Tournament` -> `many Stages`), **read-only Battlefy sync**, hybrid player identity linking, external Discord environment import (JSON/CLI or bot command for pre-created role/category/channel IDs), flexible match room types (`PrivateThread` / `PublicThread` / `TextChannel`), dual launch modes (bulk Start Round and single-match launch), and a 2-step archive/cleanup lifecycle.
- Add core live broadcast infrastructure: swappable screen-share provider abstraction with a **VDO.Ninja** `<iframe>` implementation (embedded + transparent cutout modes), Redis-backed scoped access tokens (Producer / Caster / OBS Overlay) with an abstraction ready for future Discord OAuth2, and Vietnamese-primary UI support (Web UI with `VI / EN` toggle; standalone `GitcgNetCord.Tournament` Discord bot in Vietnamese as a documented exception to `MainApp`'s English-only rule — see PR #107).
- Add independent release CI: `.github/workflows/tournament-release.yml` for tags matching `tournament-<slug>-v<x.y.z>` pushing `ghcr.io/pk9r/gitcg-netcord-tournament:<slug>-<ver>`, and update `.github/workflows/ci.yml` to verify `tournament/**` branches.

### Infrastructure Requirements
- **New PostgreSQL database:** `gitcg_tournament_db` on the existing Aspire PostgreSQL server (or remote connection string `ConnectionStrings__gitcgtournamentdb`), optional via config flag `AppBuilderOptions:EnableTournamentService`.
- **New Aspire AppHost resource:** `tournament` (`../GitcgNetCord.Tournament/GitcgNetCord.Tournament.csproj`) with HTTP `/health` check, referencing `redis` and `gitcgtournamentdb`, gated by `EnableTournamentService`.
- **Existing Redis:** Shared instance, isolated via key prefix `gitcg:tournament:*`.
- **Reverse proxy (production/staging):** Host HAProxy routes a dedicated subdomain/path prefix to `gitcg-tournament:8080` with WebSocket upgrade support for `/_blazor`.
- **Secrets:** Separate `Discord:Token` for the tournament bot (via user secrets / env / OpenBao).

## Capabilities

### New Capabilities
- `tournament-service-foundation`: Standalone `GitcgNetCord.Tournament` service isolation, separate `TournamentDbContext` database & CLI migration policy, Redis key isolation, optional Aspire wiring, external Discord provisioning import, match room lifecycle, and 2-step archive/cleanup.
- `tournament-battlefy-sync`: Multi-stage tournament model with read-only Battlefy ingestion, caching, preview-before-commit import, manual score-update reminders, and hybrid player identity mapping (auto-match + self-link + admin override).
- `tournament-live-broadcast-core`: Swappable VDO.Ninja screen-share abstraction (embedded & transparent cutout), Redis-backed Producer/Caster/OBS token authentication, 2-way real-time Bot <-> Web state sync, and bilingual web UI baseline.
- `tournament-release-workflow`: Dedicated `tournament/<slug>` branching contract, `tournament-<slug>-v<x.y.z>` Docker release workflow, and `ci.yml` verification for `tournament/**` branches.

## Impact

- New project: `src/GitcgNetCord.Tournament/GitcgNetCord.Tournament.csproj` (added to `GitcgNetCord.slnx`).
- New test project: `tests/GitcgNetCord.Tournament.Tests/GitcgNetCord.Tournament.Tests.csproj` (added to `GitcgNetCord.slnx`).
- Modified: `src/AppHost/AppHost.cs` (optional `tournament` resource + `gitcgtournamentdb` database).
- Modified: `.github/workflows/ci.yml` (add `tournament/**` branch triggers) and new `.github/workflows/tournament-release.yml`.
- Optional: `Dockerfile.tournament` (and `Dockerfile.tournament-migrate` or migration target note in Compose docs).
- Zero breaking changes to `MainApp`, `MatchTracker`, `InternalApi`, or `AppDbContext`.
