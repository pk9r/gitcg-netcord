## 1. Project Scaffold & EF Core Migrations

- [ ] 1.1 Create `src/GitcgNetCord.Tournament/GitcgNetCord.Tournament.csproj` (.NET 11 Web SDK, referencing `ServiceDefaults`, `GitcgSharp.Shared`, `GitcgSkia`, `HoyolabHttpClient`, `SharedUtils`, NetCord, Fluent UI 5.1, Aspire Npgsql/Redis) and `tests/GitcgNetCord.Tournament.Tests/GitcgNetCord.Tournament.Tests.csproj` (xUnit), adding both to `GitcgNetCord.slnx`.
- [ ] 1.2 Define `Domain/` entities (`Tournament`, `TournamentStage`, `TournamentParticipant`, `TournamentMatch`, `TournamentGame`, `TournamentDeckSubmission`, `TournamentBranding`, `TournamentAuditLog`), enums, and `ITournamentFormatRuleset` contract.
- [ ] 1.3 Implement `TournamentDbContext` (`uuidv7()` PKs, `jsonb` columns, indexes, NO cross-DB FKs, no runtime migrations in `Program.cs`).
- [ ] 1.4 Generate initial EF Core migration and verify application via CLI (never at runtime):
  - `dotnet ef migrations add InitialTournamentSchema --project src/GitcgNetCord.Tournament --startup-project src/GitcgNetCord.Tournament`
  - `dotnet ef database update --project src/GitcgNetCord.Tournament --startup-project src/GitcgNetCord.Tournament`

## 2. Aspire AppHost & CI/Release Workflow Wiring

- [ ] 2.1 Update `src/AppHost/AppHost.cs` to add feature-flagged `AppBuilderOptions:EnableTournamentService`, database `gitcgtournamentdb` (`gitcg_tournament_db`), and `tournament` project resource referencing `redis` and `gitcgtournamentdb` with `/health` check.
- [ ] 2.2 Add `Dockerfile.tournament` (and document optional Compose/HAProxy `/_blazor` routing).
- [ ] 2.3 Add `.github/workflows/tournament-release.yml` (tag pattern `tournament-<slug>-v<x.y.z>` -> `ghcr.io/<owner>/gitcg-netcord-tournament:<slug>-<ver>`) and add `tournament/**` to `.github/workflows/ci.yml`.

## 3. Core Infrastructure & Services

- [ ] 3.1 Implement `RedisTournamentStateBus` using key/channel prefix `gitcg:tournament:*` (hashed scoped token store, live state snapshots, pub-sub events).
- [ ] 3.2 Implement `TournamentTokenAuthService` and `ITournamentAccessContext` (`Producer`, `Caster`, `ObsOverlay`, plus clean seam for future Discord OAuth2).
- [ ] 3.3 Implement `BattlefyReadOnlyClient` (typed `HttpClient`, resilience, Redis short-TTL cache, defensive JSON parsing, diff preview builder) and `TournamentManifestImporter` (idempotent JSON/CLI import using `System.Text.Json`).
- [ ] 3.4 Implement `HybridIdentityLinkerService` (auto-match Discord username, self-link validation, admin override with audit log).
- [ ] 3.5 Implement `MatchRoomService` (`PrivateThread` / `PublicThread` / `TextChannel`, bulk Start Round, single-match launch), `TournamentArchiveService` (2-step match lock/archive + tournament transcript export, grace-period deletion, 24h token revocation, hard-delete guard for non-`DryRun`), and `HoyolabMatchVerifierService` (advisory on-demand `GetGcgBasicInfoAsync`).
- [ ] 3.6 Implement `ILiveStreamEmbedProvider` + `VdoNinjaEmbedProvider` (embedded + transparent cutout modes).

## 4. NetCord Bot Handlers & Blazor Web Shell

- [ ] 4.1 Wire `Program.cs` (`AddServiceDefaults`, `AddGitcgSkia`, `AddHoyolabHttpClient`, `TournamentDbContext`, Redis, NetCord Gateway bot with separate token, Blazor Interactive Server + Fluent UI 5.1, no runtime migrations).
- [ ] 4.2 Add NetCord slash commands (Vietnamese UI, Guild-only & role/permission gated): `/tournament import`, `/tournament sync-battlefy`, `/tournament link`, `/tournament round start`, `/tournament match launch`, `/tournament token`, `/tournament archive`, `/tournament verify`.
- [ ] 4.3 Add Blazor base routes (`/producer`, `/caster`, `/overlay`) with token guard middleware, `RedisTournamentStateBus` real-time subscriptions (properly disposed), VDO.Ninja embed/cutout host component, and VI/EN localization service.

## 5. Verification & Unit Tests

- [ ] 5.1 Write xUnit tests in `tests/GitcgNetCord.Tournament.Tests/` covering `TournamentManifestImporter` idempotency, `BattlefyReadOnlyClient` defensive parsing/cache, `HybridIdentityLinkerService` conflict rejection, `TournamentTokenAuthService` role scoping/expiry/revocation, `TournamentArchiveService` hard-delete guard, and `RedisTournamentStateBus` key prefixing.
- [ ] 5.2 Run scoped xUnit test suite and verify build:
  - `dotnet build src/GitcgNetCord.Tournament/GitcgNetCord.Tournament.csproj`
  - `dotnet test tests/GitcgNetCord.Tournament.Tests/GitcgNetCord.Tournament.Tests.csproj`
