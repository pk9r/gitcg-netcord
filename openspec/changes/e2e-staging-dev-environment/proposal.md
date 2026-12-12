# Proposal

## Why

End-to-end (E2E) and staging verification of `GitcgNetCord` (tracked in issue #58, and unblocking #52 and #54) is currently blocked on clean developer workstations and staging hosts:
1. Local setups lack `Discord:Token` in a ready-to-run template, while OpenBao should only be required for `Staging` deployments rather than forcing every local `Development` run to connect to OpenBao (or even possess a Discord bot token when testing DB, Web `/auth/hoyolab`, or `InternalApi`).
2. Statistics and match-tracking commands (`/card`, `/tcg`, `/card-snapshot`, `/tcg-track`) require linked `HoyolabAccount` credentials in PostgreSQL to call live HoYoLAB APIs.
3. A freshly migrated PostgreSQL database has zero `GameVersion`, `CardSnapshot`, or `TrackedMatch` history, leaving charts, daily report comparisons, and match statistics empty.

Providing a single-command Docker Compose E2E/Staging stack paired with environment-aware secret handling (OpenBao for `Staging`, direct/optional headless mode for `Development`), an explicit non-Production data seeder, and HoYoLAB mock mode lets contributors and staging environments run every feature cleanly without exposing secrets in git.

## What Changes

- Add a self-contained Docker Compose E2E/Staging stack (`docker-compose.e2e.yml` plus supporting HAProxy/TLS/env templates) that runs `postgres`, `redis`, an EF Core migration init service (`db-migrate`), a conditional data-seeding init service (`db-seed`), `main` (`GitcgNetCord.MainApp`), `match-tracker` (`GitcgNetCord.MatchTracker`), `internal-api` (`GitcgNetCord.InternalApi`), and `haproxy` (HTTP + self-signed HTTPS with `X-Forwarded-For`, `X-Forwarded-Proto`, and `/_blazor` WebSocket forwarding).
- Separate **Dev** vs. **Staging** credential handling:
  - **Staging (`ASPNETCORE_ENVIRONMENT=Staging`)**: OpenBao is configured via `.env` (`OPENBAO_ADDR`, AppRole/Token, mount/path/namespace) to supply `Discord:Token` and staging secrets.
  - **Dev (`ASPNETCORE_ENVIRONMENT=Development`)**: OpenBao is not required (`OPENBAO_*` left unset); developers either supply `Discord__Token` directly via `.env` / `dotnet user-secrets` or enable explicit headless Dev mode (`Discord:AllowHeadlessInDevelopment=true`) to start `MainApp`, `MatchTracker`, and `InternalApi` without a Discord token when testing Web (`/auth/hoyolab`), DB, and APIs.
- Add an explicit CLI dev/staging seeder (`--seed`) in `MainApp` (strictly disabled in `Production`) that idempotently seeds `DiscordUsers`, a mock `HoyolabAccount`, `ActiveHoyolabAccounts`, `GameVersions`, multi-day `CardSnapshots` (`Version`, `Daily`, `UserCustom`), and `TrackedMatches`, resolving the target Discord User ID from CLI/configuration, Discord REST application owner (when `Discord:Token` is configured), or a deterministic fallback ID in headless Dev mode.
- Add a non-Production HoYoLAB mock mode (`HoyolabMock:Enabled`, strictly disabled in `Production`) wired via an `HttpMessageHandler` on `HoyolabHttpClient` so requests using the synthetic mock token return consistent `GcgBasicInfo`, `GcgCardList`, `GcgMatchList`, `DeckList`, and `GameRecordCard` responses across `MainApp`, `MatchTracker`, and `InternalApi`, while real `HoyolabAccount` tokens continue calling live HoYoLAB endpoints untouched.
- Add `.env.e2e.example` with separate Dev and Staging sections and update `.gitignore` to exclude `.env*` secret files and generated local TLS certificates.

## Capabilities

### New Capabilities
- `e2e-staging-compose`: Self-contained Docker Compose stack (`postgres`, `redis`, `db-migrate`, `db-seed`, `main`, `match-tracker`, `internal-api`, `haproxy`) with environment-aware secret injection (Dev without OpenBao, Staging with OpenBao) and reverse-proxy TLS/WebSocket routing for E2E and staging verification.
- `hoyolab-mock-mode`: Non-Production (`!IsProduction()`) HTTP delegation layer on `HoyolabHttpClient` that serves deterministic synthetic HoYoLAB responses for mock credentials while passing real HoYoLAB credentials through to upstream APIs.
- `dev-stats-seeding`: Explicit, idempotent non-Production CLI seeder (`--seed`) that populates `HoyolabAccount`, `GameVersion`, `CardSnapshot`, and `TrackedMatch` data bound to a target Discord user, the bot application owner, or a headless fallback ID.

### Modified Capabilities
- `bot-readiness-monitoring`: Allow an explicit `Development`-only headless opt-in (`Discord:AllowHeadlessInDevelopment=true`) to bypass Discord token validation and Gateway startup when `Discord:Token` is omitted, while keeping fail-fast validation mandatory by default and unconditionally in `Staging` and `Production`.

## Impact

- **New infrastructure**: Containerized `postgres`, `redis`, `db-migrate`, `db-seed`, and `haproxy` services in `docker-compose.e2e.yml` (existing `src/AppHost/AppHost.cs` Aspire orchestration remains untouched for native IDE debugging).
- **Affected projects**:
  - `src/HoyolabHttpClient` (optional non-Production mock `DelegatingHandler` + `HoyolabMockOptions`)
  - `src/GitcgNetCord.Core` (shared seeding data/helpers, configuration options, and headless Dev startup guard)
  - `src/GitcgNetCord.MainApp` (`--seed` CLI subcommand handling and conditional headless `Development` Gateway registration in `Program.cs`)
  - `src/GitcgNetCord.MatchTracker` and `src/GitcgNetCord.InternalApi` (inherit `HoyolabMock` registration automatically via `AddHoyolabCoreServices()`, plus headless `Development` REST guard when `Discord:Token` is omitted)
  - `tests/GitcgNetCord.MainApp.Tests` (unit tests for `HoyolabMock`, `DevStatsSeeder`, and `AllowHeadlessInDevelopment` guard)
  - Repo root & deploy templates (`.gitignore`, `.env.e2e.example`, `docker-compose.e2e.yml`, `deploy/e2e/haproxy.cfg`, helper script for local self-signed cert generation)
