## Context

`gitcg-netcord` currently comprises `MainApp` (Discord Gateway bot + Blazor Interactive Server auth page), `MatchTracker` (polling worker), `InternalApi` (Gateway-free internal REST API), and shared libraries (`GitcgNetCord.Core`, `GitcgSkia`, `GitcgSharp.Shared`, `HoyolabHttpClient`, `ServiceDefaults`, `SharedUtils`). All services run on .NET 11 and Aspire 17.0.1 with PostgreSQL 18.3 and Redis 8.

Each competitive GITCG tournament varies significantly in format rules (e.g., Deck-Swap + Armageddon vs Conquest) and broadcast overlay design. To keep `MainApp` stable and allow each event to be frozen cleanly on its own release branch (`tournament/<slug>`), shared tournament infrastructure belongs on `dev`/`main` inside a standalone optional service.

## Goals / Non-Goals

**Goals:**
- Isolate tournament runtime, Discord bot token, Blazor web server, and database schema from `MainApp` and `InternalApi`.
- Provide reusable building blocks for Battlefy read-only sync, external Discord environment import, match room lifecycle, 2-step archive/cleanup, VDO.Ninja screen-share embedding, scoped Redis token auth, and real-time Bot <-> Web sync.
- Match repository CI/release conventions (`tracker-release.yml`, `internal-api-release.yml`) for `tournament-<slug>-v<x.y.z>` images.

**Non-Goals:**
- Implementing event-specific rulesets (`Bo3` Swap + Armageddon, `Grand Final` Genius Crown Bo5/Bo7) or bespoke event overlays — those live on `tournament/star-cup-winter-moon` (see separate proposal / issue #103).
- Writing scores back to Battlefy (no official public write API exists).
- Self-hosting LiveKit SFU or coturn TURN servers in MVP (VDO.Ninja iframe behind an abstraction suffices for the 2–4 week timeline).
- Building full Discord OAuth2 login in MVP (keep clean authorization interface for future addition).

## Decisions

### 1. Layered Architecture inside `src/GitcgNetCord.Tournament`
Separate concerns strictly into:
- **`Domain/`**: Entities (`Tournament`, `TournamentStage`, `TournamentParticipant`, `TournamentMatch`, `TournamentGame`, `TournamentDeckSubmission`, `TournamentBranding`, `TournamentAuditLog`), enums (`TournamentStatus`, `MatchRoomType`, `IdentitySource`, `TournamentAccessRole`), and extensible ruleset/format interfaces (`ITournamentFormatRuleset`).
- **`Infrastructure/`**:
  - `Persistence/TournamentDbContext.cs` (`uuidv7()` PKs, `jsonb` columns matching existing repo conventions, NO cross-DB FKs to `AppDbContext`, scalar IDs only, separate `Migrations/` folder).
  - `Battlefy/BattlefyReadOnlyClient.cs` (typed `HttpClient`, resilience handler, Redis short-TTL caching under `gitcg:tournament:battlefy:*`, defensive schema parsing).
  - `LiveState/RedisTournamentStateBus.cs` (token store `gitcg:tournament:auth:*`, ephemeral live state `gitcg:tournament:live:*`, pub-sub `gitcg:tournament:events:*`).
  - `Provisioning/TournamentManifestImporter.cs` (idempotent JSON/CLI import using `System.Text.Json` .NET 11 metadata APIs).
  - `Streaming/VdoNinjaEmbedProvider.cs` implementing `ILiveStreamEmbedProvider`.
- **`Services/`**: Match room orchestrator, 2-step archive/cleanup service, hybrid identity linker, on-demand HoYoLAB post-match verifier (`HoyolabHttpClientService.GetGcgBasicInfoAsync`), deck scanner adapter (consuming `IDeckImageScannerService` from `GitcgSharp.Shared`/`GitcgSkia`), and `TournamentTokenAuthService`.
- **`Bot/`**: NetCord Gateway modules/slash commands/component interactions (Vietnamese user-facing text — documented exception to `MainApp`'s English-only rule; see PR #107).
- **`Components/`**: Blazor Interactive Server UI (Fluent UI 5.1) — Producer, Caster Room, and OBS Overlay shell components, plus VI/EN localization service.

### 2. Separate Database on Existing Aspire PostgreSQL Server
- Add `gitcgtournamentdb` (`"gitcg_tournament_db"`) in `src/AppHost/AppHost.cs` when `AppBuilderOptions:EnableTournamentService` is `true` (default `false` so existing dev setups are unaffected).
- Follow `optimizing-ef-core-queries` practices: `AsNoTracking()` for read-only overlay/list queries, indexed `(TournamentId, StageId, RoundNumber, Status)` lookup keys, explicit projections for live views, and scalar-only IDs (`ulong DiscordUserId`, `ulong GuildId`, `string? GenshinUid`).
- **Migration policy:** Never invoke `Database.Migrate()` or `Database.EnsureCreated()` in `Program.cs`. All schema changes run via `dotnet ef migrations add` / `dotnet ef database update` with `--project src/GitcgNetCord.Tournament --startup-project src/GitcgNetCord.Tournament`.

### 3. Aspire `AppHost` & `ServiceDefaults` Integration
- Wire `tournament` project with `builder.AddServiceDefaults()` (OpenTelemetry, resilience, `/health`, `/alive`).
- Reference `redis` and `gitcgtournamentdb` with `WaitFor(...)` (matching `main`, `match-tracker`, `internal-api` remote/local toggles).
- Reverse proxy: expose port `8080` in Docker Compose/production behind HAProxy on a dedicated subdomain/path forwarding `/_blazor` WebSockets and `X-Forwarded-For`/`X-Forwarded-Proto`.

### 4. Scoped Token Auth & Blazor Interactive Server Sync
- Reuses the Redis token pattern already proven by `HoyolabWebAuthSessionStore` in `MainApp`, generalized into `ITournamentAccessContext` with roles: `Producer`, `Caster`, `ObsOverlay`.
- Tokens are stored hashed (SHA-256) in Redis under `gitcg:tournament:auth:*` with configurable TTL (revoked/expired 24h after `/tournament archive`).
- Blazor Interactive Server circuits subscribe to `RedisTournamentStateBus` events (with `IDisposable` cleanup to prevent circuit leaks) for instant Bot <-> Web updates.

### 5. SkiaSharp Memory Safety
- Reuse `GitcgSkia`'s `DeckImageCreatorCollection`, `GitcgNetCord.Core`'s `CopySharingCodeComponentInteraction` (moved from `MainApp` in PR #107 / `shared-tournament-helpers`), and `IDeckImageScannerService` (from #102) without copying native rendering code; ensure every generated image `Stream` is disposed (`await using`) immediately after Discord attachment upload.

### 6. Git Branching & Release Workflow
- Core foundation and shared deck scanner live on `dev` / `main`.
- Individual events branch from `main` as `tournament/<slug>` (e.g., `tournament/star-cup-winter-moon`).
- `.github/workflows/tournament-release.yml` validates tag `^tournament-[a-z0-9-]+-v[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$`, invokes `ci.yml`, and pushes `ghcr.io/<owner>/gitcg-netcord-tournament:<slug>-<version>`.
- `.github/workflows/ci.yml` adds `tournament/**` to `push.branches` and `pull_request.branches`.

## Risks / Trade-offs

- **[Risk] Battlefy unofficial JSON endpoints may change shape or block requests** -> *Mitigation:* Wrap behind `BattlefyReadOnlyClient` with Redis cache, preview-before-commit, and JSON/manual fallback import.
- **[Risk] Discord 500-channel server cap when using `TextChannel` mode** -> *Mitigation:* Support `PrivateThread`/`PublicThread` options, lock/archive immediately on match completion, and export transcripts + delete text channels after archive grace period.
- **[Risk] Public VDO.Ninja signaling outage during a live broadcast** -> *Mitigation:* Keep `ILiveStreamEmbedProvider` swappable and support transparent cutout mode so OBS can fall back to direct capture/Discord stream seamlessly.
- **[Risk] Token leak grants Producer access** -> *Mitigation:* Store SHA-256 token hashes, separate Producer/Caster/OBS scopes, expose rotation/revocation commands in Discord, and auto-expire after tournament archival.

## Open Questions

- Exact Battlefy payload field names for custom Discord username / Genshin UID registration fields should be captured from the target Star Cup tournament JSON before finalizing `BattlefyReadOnlyClient` field mapping.
- Production HAProxy subdomain/path choice (e.g., `tournament.<domain>` vs `/tournament/`) is an ops deployment decision.
