# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [4.1.1] - 2027-01-01

*(`GitcgNetCord.MatchTracker` remains on **`tracker-v2.0.0`** and `GitcgNetCord.InternalApi` remains on **`internal-api-v1.0.0`**. No new EF Core migrations since `20261213024615_MigrateTrackedMatchesIdToUuidv7`.)*

### Fixed

- **`Scan Deck Image` Message Context Menu Parameter Binding (`#113`, PR #114)**:
  - Moved `RestMessage targetMessage` after `ApplicationCommandContext context` in `ScanDeckImageMessageCommand.ExecuteAsync` so NetCord Minimal APIs bind the message target as a command parameter instead of attempting DI resolution (`System.InvalidOperationException: No service for type 'NetCord.Rest.RestMessage' has been registered.`).
  - Added regression test `ScanDeckImageMessageCommand_BindsTargetMessageAfterContext_ForNetCordDI` in `tests/GitcgNetCord.MainApp.Tests/DeckImageScanningIntegrationTests.cs`.

## [4.1.0] - 2026-12-31

*(`GitcgNetCord.MatchTracker` remains on **`tracker-v2.0.0`** and `GitcgNetCord.InternalApi` remains on **`internal-api-v1.0.0`**. No new EF Core migrations since `20261213024615_MigrateTrackedMatchesIdToUuidv7`.)*

### Added

- **Shared SkiaSharp Deck Image Scanner (`#102`, PR #108)**:
  - Added border-invariant `1200x1630` deck image slicing, RGB thumbnail + horizontal/vertical dHash descriptor extraction, and `HybridCache`/Redis-backed card fingerprint indexing in `GitcgSkia` / `GitcgSharp.Shared` (supports Dynamic Skin gold borders and Arcane Legend borders, aspect-ratio-preserving resized/compressed exports, PNG/JPEG/WebP up to 10 MB, and deterministic native object disposal).
  - Added **`/deck-scan`** slash command (keeping `/deck` unchanged) with optional `type`, `validation_rule`, and `lang` parameters, replying via ComponentsV2 with rendered deck preview, 68-character sharing code, copy-code button, and low-confidence slot warnings in English.
  - Added **`Scan Deck Image`** Message Context Menu command (Guild, Bot DM, and DM contexts), always replying ephemerally via ComponentsV2 and scanning up to 4 attachments (with `MessageSnapshots` fallback).
  - Extended `CardCodeGatewayHandler` to automatically scan supported image attachments in registered `DiscordCardCodeChannel`s (and child threads) when no valid 68-character text sharing code is present (`🔍` → `✅` or `❌`), preserving text-code precedence and silently ignoring messages with more than 4 image attachments.
  - Optional configuration overrides available via the `DeckImageScanner` configuration section (`MaxFileSizeBytes`, `MaxDimensionPx`, `MaxPixels`, `AspectRatioTolerance`, `InnerCropRatio`, `ConfidenceThreshold`, `MinScoreMargin`, `MaxConcurrentArtworkDownloads`, `MaxAttachmentsPerMessage`, `FingerprintCacheTtl`, `AllowedContentTypes`).
- **Startup Fingerprint Warmup Worker (`#111`)**:
  - Added single-shot non-blocking `DeckFingerprintWarmupWorker` (`BackgroundService`) in `GitcgNetCord.MainApp` to warm the shared `en-us` catalog fingerprint index once after startup without delaying `/alive`, `/health`, or Discord gateway login (skipped in `--seed` mode; isolates transient failures with warning logs and falls back to lazy build).

### Fixed

- **Partial Fingerprint Cache Protection & `HybridCache` Payload Limit (`#111`)**:
  - Updated `CardFingerprintIndexService` to probe `HybridCache` with `DisableUnderlyingData`, serialize cold builds with `SemaphoreSlim`, and persist via `SetAsync` only when all role and action cards succeed so partial indexes from transient HoYoLAB errors are never cached for the full 24-hour TTL.
  - Increased `HybridCacheOptions.MaximumPayloadBytes` to `8 MiB` (`8 * 1024 * 1024`) in `MainApp` (`Program.cs`) because the serialized 642-card fingerprint index (~2.6 MiB JSON) exceeded `HybridCache`'s default `1 MiB` limit and failed to persist in Redis.

### Upgrade & Operational Notes

- **MainApp-Only Upgrade & Rollback**: Only `ghcr.io/pk9r/gitcg-netcord` (`release-v4.1.0`) needs to be updated (`docker compose pull bot && docker compose up -d bot`). No database migration or `MatchTracker` / `InternalApi` restart is required. To roll back, pin `ghcr.io/pk9r/gitcg-netcord:release-v4.0.1` and recreate `bot`.
- **Memory Sizing**: Cold warmup caches 642 raw HoYoLAB card artworks in Redis (~370–380 MiB used in Redis) and peaks around ~700 MiB RAM in `MainApp` (~92 MiB RAM and ~127 ms warmup on subsequent warm restarts). Ensure Redis has at least `512 MiB–1 GiB` and `MainApp` has at least `1 GiB` available RAM.
- **Discord Bot Permission**: Ensure the bot holds **`Add Reactions`** in registered card-code channels so auto-scan can transition `🔍` → `✅` / `❌`.

## [4.0.1] - 2026-12-25

*(`GitcgNetCord.MatchTracker` remains on **`tracker-v2.0.0`** and `GitcgNetCord.InternalApi` remains on **`internal-api-v1.0.0`**. No new EF Core migrations since `20261213024615_MigrateTrackedMatchesIdToUuidv7`.)*

### Fixed

- **Reverse-Proxy `ForwardedHeadersOptions` & Web Auth Rate Limiting (`#52`, PR #60)**:
  - Added validated `ForwardedProxyOptions` (`ForwardedHeaders` configuration section: `TrustPrivateNetworks` default `true`, `KnownIPNetworks`, `KnownProxies`, `ForwardLimit` default `1`) via `AddForwardedHeadersConfiguration()` and `AddHoyolabWebAuthRateLimiter()` in `GitcgNetCord.MainApp`, replacing the temporary `TrustAllProxies` toggle.
  - Preserved default loopback proxy trust while trusting RFC 1918 / IPv6 ULA subnets by default so `X-Forwarded-For` per-client IP rate limiting and `X-Forwarded-Proto` scheme awareness work reliably behind containerized reverse proxies.

### Changed

- **Template Route Cleanup in `MainApp` (`#53`, PR #97)**:
  - Removed the default Blazor template `Home.razor` (`/`) and sample `GET /api/` endpoint from `GitcgNetCord.MainApp` so both routes return `404 Not Found`.
- **E2E / Staging Compose Stack, HoYoLAB Mock Mode, & Stats Seeder (`#58`)**:
  - Added `docker-compose.e2e.yml`, `HoyolabMockOptions` / `MockHoyolabDelegatingHandler` (`HoyolabHttpClient`), headless dev mode guard (`Discord:AllowHeadlessInDevelopment`), and `DevStatsSeeder` (`--seed` entrypoint in `MainApp`) for isolated local/staging verification behind HAProxy.

## [4.0.0] - 2026-12-13

*(Accompanied by the coordinated standalone MatchTracker release **`tracker-v2.0.0`**. `GitcgNetCord.InternalApi` is unaffected and remains on **`internal-api-v1.0.0`**.)*

### Breaking Changes

- **PostgreSQL `18+` Requirement & Historical `TrackedMatches.Id` Rewrite (`perf/issue-70-tracked-matches-uuidv7`, PR #72)**:
  - Migrated `TrackedMatches.Id` from application-generated UUIDv4 (`Guid.NewGuid()`) to PostgreSQL 18+ native `DEFAULT uuidv7()` (`AppDbContext`, `TrackedMatchService.RecordMatchAsync`, migration `20261213024615_MigrateTrackedMatchesIdToUuidv7`).
  - Self-hosted deployments still running PostgreSQL 17.x or earlier **MUST** upgrade to **PostgreSQL 18+** before applying this migration (`uuidv7([shift interval])` is built into PostgreSQL 18+, and `postgres:18+` Docker containers mount `/var/lib/postgresql`).
  - Backfilling existing rows rewrites historical UUIDv4 primary keys to timestamp-ordered UUIDv7 values based on `CreatedAt`, which invalidates `ttrk-toggle:{matchId}` button `custom_id`s on previously sent Discord match notification messages (`TcgTrackToggleComponentInteraction` continues responding gracefully with an ephemeral not-found notice).
- **`MatchTracker` Decoupled from `GitcgSkia` & Discord REST (`refactor/issue-71-decouple-match-tracker`, PR #73, `tracker-v2.0.0`)**:
  - `GitcgNetCord.MatchTracker` no longer renders Skia images or sends Discord REST messages directly, and no longer requires `Discord:Token` or bundles `GitcgSkia` / `NetCord.Rest`. Instead, it persists detected matches to PostgreSQL and publishes compact `MatchDetectedEvent` payloads to Redis Streams (`gitcg:match-tracking:notifications`).
  - Self-hosted deployments using `/tcg-track` **MUST** upgrade `GitcgNetCord.MainApp` (`release-v4.0.0`) and `GitcgNetCord.MatchTracker` (`tracker-v2.0.0`) together for this cutover so `MainApp`'s `MatchNotificationConsumerWorker` consumes the stream, renders `match-card.png`, and delivers Discord notifications. Subsequent `GitcgSkia` updates only require updating `MainApp`.

### Upgrade & Migration Notes

- **Database Migration (`20261213024615_MigrateTrackedMatchesIdToUuidv7`)**: Sets `DEFAULT uuidv7()` on `"TrackedMatches"."Id"` and idempotently backfills existing non-v7 rows using `uuidv7("CreatedAt" - clock_timestamp())`. Upgrade PostgreSQL to `18+` first, then apply before starting `release-v4.0.0` / `tracker-v2.0.0`:
  ```powershell
  dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp
  ```
  *(For dedicated Docker/database servers without the .NET SDK, generate an idempotent SQL script via `dotnet ef migrations script --idempotent` and apply with `psql`.)*
- **Optional Post-Backfill Index Maintenance**: After applying `20261213024615_MigrateTrackedMatchesIdToUuidv7`, run the following outside a transaction block to compact `PK_TrackedMatches` and refresh planner statistics:
  ```sql
  REINDEX INDEX CONCURRENTLY "PK_TrackedMatches";
  VACUUM ANALYZE "TrackedMatches";
  ```
- **Documentation**: Updated [`docs/wiki/Database-and-Redis-Setup.md`](docs/wiki/Database-and-Redis-Setup.md), [`docs/wiki/Self-Hosting-and-Deployment.md`](docs/wiki/Self-Hosting-and-Deployment.md), [`docs/wiki/Home.md`](docs/wiki/Home.md), and [`docs/wiki/Home-vi.md`](docs/wiki/Home-vi.md) for PostgreSQL 18+ and the Redis Streams `MatchTracker` architecture.

### Changed

- **Decoupled Match-Tracking Notification Pipeline (`#71`, PR #73, `tracker-v2.0.0`)**:
  - Split `CoreServiceCollectionExtensions.AddMatchTrackingCoreServices()` into `AddMatchTrackingPollingCoreServices()`, `AddMatchTrackingDeliveryCoreServices()`, and `AddRedisStreamMatchNotificationDispatcher()`, adding `IMatchNotificationDispatcher` (`MatchDetectedEvent`, `MatchTrackingStreamSerializer`, `RedisStreamMatchNotificationDispatcher`, `DirectMatchNotificationDispatcher`, `NullMatchNotificationDispatcher`) and updating `MatchTrackingProcessor` and `MatchTrackingOptions` (`NotificationStreamKey`, `NotificationConsumerGroup`, `NotificationConsumerName`).
  - Added `MatchNotificationConsumerWorker` in `GitcgNetCord.MainApp` using `XREADGROUP`, `XAUTOCLAIM` (reclaiming stale pending entries across container restarts), and `XACK`.
  - Removed `GitcgSkia` and `NetCord.Hosting.Services` from `GitcgNetCord.MatchTracker` and its `Dockerfile`, and updated `.github/workflows/ci.yml` `docker-smoke` checks to assert `MatchTracker` excludes `GitcgSkia.dll` / `libSkiaSharp.so` while `MainApp` retains them.

### Fixed

- **Circular Character Avatars in Match Tracking Images (`#69`, PR #74)**:
  - Passed `circular: true` to `CardStatsSkiaHelpers.DrawCardIconOrPlaceholder` in `MatchCardImageCreator` and `MatchStatsOverviewImageCreator` so circular HoYoLAB character portraits match `DashboardCardStatsImageCreator` and `MetaMatrixPanelRenderer`, and updated the 4 affected golden baselines in `tests/GitcgSkia.Tests/GoldenImages/`.
- **Hybrid CJK Font Fallback Across Skia Image Creators (`#68`, PR #75)**:
  - Embedded `NotoSansJP-Regular.otf` and `NotoSansJP-Bold.otf` (with SIL OFL `LICENSE`) in `src/GitcgSkia/assets/fonts/Noto_Sans_JP/` (`SkAssetsUtils`) and added `SkTextFallback` / `SkFallbackFontSet` (`SkTypefaceBundle`) to split unsupported glyphs into multi-script runs with `SKFontManager.Default.MatchCharacter(...)` fallback while preserving bit-for-bit Latin rendering.
  - Applied fallback measurement, truncation, initials extraction, and text drawing across `CardStatsSkiaHelpers`, `MatchCardImageCreator`, `MatchStatsOverviewImageCreator`, `DashboardCardStatsImageCreator`, `ChartsCardStatsImageCreator` (`MetaMatrixPanelRenderer`, `TrendPanelRenderer`), `GameBackgroundDeckImageCreator`, and `GenshincardsDeckImageCreator`, with `match-card-cjk.png` golden baseline and unit coverage in `tests/GitcgSkia.Tests/SkTextFallbackTests.cs`.

## [3.4.0] - 2026-12-13

*(Accompanied by the coordinated standalone MatchTracker release **`tracker-v1.2.0`** and the inaugural standalone InternalApi release **`internal-api-v1.0.0`**.)*

### Breaking Changes

- **Daily Report Trigger API Extracted from `MainApp` into Standalone `GitcgNetCord.InternalApi` (`internal-api-v1.0.0`)**:
  - Removed `DailyReportEndpoints` (`POST /api/reports/daily/trigger`) and OpenAPI/Scalar registration from `GitcgNetCord.MainApp` (`Program.cs`), moving them into a dedicated Gateway-free HTTP service (`src/GitcgNetCord.InternalApi`, `InternalApiHost.Build`).
  - Self-hosted deployments and external schedulers calling `POST /api/reports/daily/trigger` MUST deploy the new `ghcr.io/pk9r/gitcg-netcord-internal-api` container (`internal-api-v1.0.0` / `:latest`) on a private/internal network (`127.0.0.1` or internal Docker network) alongside `MainApp` (`release-v3.4.0`), sharing PostgreSQL, Redis, and `Discord:Token` / OpenBao configuration. (`DailySnapshotWorker` and `VersionSnapshotWorker` remain in `MainApp`.)

### Upgrade & Migration Notes

- **No Database Migrations Required**: `v3.4.0` introduces no database schema changes and requires no new EF Core migrations (`dotnet ef migrations has-pending-model-changes` reports zero pending changes).
- **Coordinated Multi-Service Upgrade (`release-v3.4.0`, `tracker-v1.2.0`, `internal-api-v1.0.0`)**:
  - Upgrade `GitcgNetCord.MainApp` (`release-v3.4.0`) and `GitcgNetCord.MatchTracker` (`tracker-v1.2.0`) together so real-time match notifications include the new SkiaSharp match cards and Today's W-L / Streak context (`GitcgSkia` and `GitcgSharp.Shared` are now bundled in the `MatchTracker` image).
  - Deploy `GitcgNetCord.InternalApi` (`internal-api-v1.0.0`) if your environment triggers daily reports via `POST /api/reports/daily/trigger`. See [`docs/wiki/Self-Hosting-and-Deployment.md`](docs/wiki/Self-Hosting-and-Deployment.md).

### Added

- **Interactive `/tcg-track stats` & Skia Match-Tracker Reports (`improve-match-tracker-reports`, `tracker-v1.2.0`)**:
  - Added `IMatchCardImageCreator` / `MatchCardRenderData` and `IMatchStatsOverviewImageCreator` / `MatchStatsOverviewRenderData` in `GitcgSharp.Shared`, implemented by `MatchCardImageCreator` and `MatchStatsOverviewImageCreator` in `GitcgSkia` with deterministic native object disposal, offline preview scenarios (`match-card`, `match-stats`), and golden visual regression baselines in `tests/GitcgSkia.Tests/`.
  - Consolidated `/tcg-track stats` (`TcgTrackSlashCommand`, `TcgTrackStatsComponentInteraction`) into a single public interactive message with invoker-scoped `Overview` | `Lineups` | `Characters` | `Matchups` tabs and `7d` | `30d` | `All` timeframe buttons backed by `IDistributedCache`, attaching the Skia overview PNG on `Overview` (with text-embed fallback) and showing character names alongside emojis in lineup rankings.
  - Upgraded `MatchNotificationDeliveryService` and `MatchTrackingProcessor` in `GitcgNetCord.MatchTracker` (`AddHttpClient()`, `AddGitcgSkia()`, updated `Dockerfile`) to render Skia match cards alongside a compact **Current Streak** and **Today's W-L** (`04:00 AM` server reset boundary via `TrackedMatchService.GetNotificationContextAsync`) embed, with clean text-embed fallback.
  - Updated bilingual player wiki guides (`docs/wiki/TCG-Match-Tracking.md`, `docs/wiki/TCG-Match-Tracking-vi.md`).
- **Standalone InternalApi Service (`separate-internal-api`, `internal-api-v1.0.0`)**:
  - Extracted shared daily snapshot and report delivery services (`CardSnapshotService`, `ICardStatsCalculator`/`CardStatsCalculator`, `DailyReportDeliveryService`, `DailySnapshotProcessor`, `DailyReportModels`, `PeriodicStatsResult`) into `GitcgNetCord.Core` (`AddDailyReportCoreServices()`), migrating `DailyReportDeliveryService` from `GatewayClient` to `NetCord.Rest.RestClient`.
  - Added `src/GitcgNetCord.InternalApi` (`InternalApiHost.Build` with `AddDiscordRest`, `MapDailyReportEndpoints()`, `Development`-only OpenAPI/Scalar at `/openapi/v1.json` and `/scalar/v1`, `/health`, and `/alive`), wired `internal-api` into `src/AppHost/AppHost.cs` and `GitcgNetCord.slnx`, and added `src/GitcgNetCord.InternalApi/Dockerfile` plus `.github/workflows/internal-api-release.yml` (`internal-api-v*` -> `ghcr.io/pk9r/gitcg-netcord-internal-api`).
- **Standalone Skia Preview CLI & Golden Visual Regression Tests (`skia-image-preview`)**:
  - Added `tools/GitcgSkia.Preview` (registered in `GitcgNetCord.slnx`) to render `Simplest`, `GameBackground`, `Genshincards`, `Dashboard`, `Charts`, `match-card`, and `match-stats` PNGs plus a self-contained `index.html` gallery locally without PostgreSQL, Redis, Aspire, or Discord credentials (`--creator`, `--out`, `--open`, `--live`, `DiskCachingHttpMessageHandler`, `DeckRenderFixtures`, `CardStatsRenderFixtures`, `SyntheticIconHttpMessageHandler`).
  - Added tolerant golden-image visual regression tests (`VisualRegressionAssert`, `VisualRegressionTests`, `VisualRegressionAssertTests`, `FixtureAndPreviewToolTests`, `UPDATE_GOLDEN_IMAGES=1` workflow, `TestResults/visual-diffs/` mismatch artifacts) and documented local preview testing in `docs/skia-image-testing.md`.

### Changed

- **Stats Inclusion Toggle Restriction (`improve-match-tracker-reports`)**:
  - Added `MatchTrackingOptions.ToggleableMatchTypes` (default `["Teammate Invitation"]`) and `MatchTypeWhitelistFilter.IsToggleable`, hiding `ttrk-toggle` on random matchmaking modes (`Matching Mode`, `Arena of Champions`), enforcing the restriction in `TrackedMatchService.ToggleStatsInclusionAsync` and `TcgTrackToggleComponentInteraction`, and refreshing Today's W-L / Streak in-place when toggled.
- **CI Container Smoke Checks**:
  - Added a `docker-smoke` job in `.github/workflows/ci.yml` verifying published Blazor static assets in `MainApp` (`wwwroot/_framework/blazor.web.js` and `GitcgNetCord.MainApp.staticwebassets.endpoints.json`) and SkiaSharp runtime assets in `MatchTracker` (`GitcgSkia.dll` and native `libSkiaSharp.so`).

### Fixed

- **Published Blazor Web Assets (`fix-blazor-web-js-publish`)**:
  - Added `<RequiresAspNetWebAssets>true</RequiresAspNetWebAssets>` to `src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj` and updated `src/GitcgNetCord.MainApp/Components/App.razor` to reference `@Assets["_framework/blazor.web.js"]` so `dotnet restore` before copying `.razor` files in Docker builds preserves fingerprinted Blazor static web assets via `app.MapStaticAssets()`.

## [3.3.0] - 2026-12-11

### Upgrade & Migration Notes

- **No Database Migrations Required**: `v3.3.0` introduces no database schema changes and requires no new EF Core migrations. `GitcgNetCord.MatchTracker` is functionally unaffected and remains on `tracker-v1.1.0`.
- **Optional Web HoYoLAB Login (`HoyolabWebAuth__PublicBaseUrl`)**:
  - When `HoyolabWebAuth__PublicBaseUrl` is omitted, `/hoyolab add` continues opening the manual `ltuid_v2`/`ltoken_v2` modal directly with no deployment changes.
  - To enable **Login with Password (Web)** (`/auth/hoyolab`), configure `HoyolabWebAuth__PublicBaseUrl` (HTTPS) alongside optional rate-limit/TTL settings (`HoyolabWebAuth__SessionTtlMinutes`, `HoyolabWebAuth__MaxLoginAttemptsPerSession`, `HoyolabWebAuth__UserRateLimitMaxAttempts`, `HoyolabWebAuth__UserRateLimitWindowMinutes`), and configure your reverse proxy to forward `X-Forwarded-For`, `X-Forwarded-Proto`, WebSocket upgrades for `/_blazor`, and Blazor/Fluent UI static asset paths (`/auth/hoyolab`, `/_blazor`, `/_framework/`, `/_content/`, `/js/`, `/app.css`, `/GitcgNetCord.MainApp.styles.css`) while keeping `/api/*`, `/health`, and `/alive` private. See [`docs/wiki/Self-Hosting-and-Deployment.md`](docs/wiki/Self-Hosting-and-Deployment.md).

### Added

- **Web-Based HoYoLAB Password Login (`add-hoyolab-password-login`)**:
  - Updated `/hoyolab add` (`AddHoyolabAccountComponentInteraction`) and the `Add account` button on `/hoyolab list` (`HoyolabAccountModule`) to offer **Login with Password (Web)** alongside **Enter Token Manually** when `HoyolabWebAuth:PublicBaseUrl` is configured, falling back directly to the manual token modal otherwise.
  - Added a single-use Redis-backed Blazor Interactive Server login flow at `/auth/hoyolab` styled with Microsoft Fluent UI Blazor `5.1.0` (`Microsoft.FluentUI.AspNetCore.Components`, `Microsoft.FluentUI.AspNetCore.Components.Icons`, `HoyolabLogin.razor`, `AuthLayout.razor`, `GeetestWidget.razor`, `EmailOtpStep.razor`, `CharacterSelectorStep.razor`).
  - Added HoYoLAB passport (`webLoginByPassword`) and verifier client support (`HoyolabHttpClientService`, `AigisChallenge`, `VerifyChallenge`, `LoginAttemptResult`) handling interactive GeeTest v3 (`x-rpc-aigis`, `wwwroot/js/hoyolab-geetest.js`), New-Device Email OTP (`x-rpc-verify`), multi-character selection, transient password handling (`Cache-Control: no-store`), `HoyolabWebAuthOptions` rate limiting (`HoyolabWebAuthSessionStore`, `HoyolabWebAuthWorkflowService`), `UseForwardedHeaders()` in `Program.cs`, and automatic Discord completion notices with `[ Enable Daily Snapshot ]` onboarding (`HoyolabWebAuthCompletionService` via interaction update or DM fallback).
  - Updated bilingual player wiki and deployment guides (`docs/wiki/HoYoLAB-Account-Management.md`, `docs/wiki/HoYoLAB-Account-Management-vi.md`, `docs/wiki/Self-Hosting-and-Deployment.md`).

### Changed

- **HoYoLAB Auth & Card Charts CodeFactor Refactors**:
  - Simplified non-success login mapping and complexity across `HoyolabWebAuthWorkflowService`, `HoyolabHttpClientService`, and `wwwroot/app.css`.
  - Decomposed `ChartsCardStatsImageCreator` into internal panel/helper renderers (`ChartDrawingHelpers`, `MetaMatrixPanelRenderer`, `TrendPanelRenderer`, `ScatterCollisionResolver`) with explicit arithmetic precedence (`SA1407`), preserving pixel-identical PNG rendering and updating `ChartsCardStatsRenderingTests`.

### Fixed

- **Local Aspire Dev Connection Strings**: Updated `src/AppHost/appsettings.Development.json` to connect to `127.0.0.1` instead of `localhost` for local PostgreSQL and Redis development services.

## [3.2.0] - 2026-12-08

### Upgrade & Migration Notes

- **Database Migration (`20261208051914_UseGameUidForCardSnapshots`)**: Replaces `HoyolabAccountId` on `CardSnapshots` with `GameUid` (`varchar(10)`) and `Region` (`varchar(10)`), makes `DiscordUserId` nullable (retained for `UserCustom` snapshots and cleared to `NULL` for `Daily`/`GameVersion` snapshots), replaces per-account indexes with `(GameUid, Name)` and `(GameUid, CreatedAt)`, backfills `GameUid` and `Region` from `HoyolabAccounts`, cleans up unresolvable rows, and deduplicates overlapping system/custom names. Apply the migration before starting `release-v3.2.0` (`GitcgNetCord.MatchTracker` does not query `CardSnapshots` and remains unchanged at `tracker-v1.1.0`):
  ```powershell
  dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp
  ```
  *(For dedicated Docker/database servers without the .NET SDK, generate an idempotent SQL script via `dotnet ef migrations script --idempotent` and apply with `psql`.)*

### Added

- **Non-Active Account Snapshot & Report Support (`store-snapshots-by-game-uid`)**:
  - Updated `DailySnapshotProcessor`, `/api/reports/daily/trigger`, and `VersionSnapshotWorker` to process all non-deleted `HoyolabAccounts` rather than only active links, so opted-in secondary/non-active accounts capture `Daily` and `GameVersion` snapshots and receive daily reports.
  - Added an optional `account` parameter with UID autocomplete to `/card-snapshot daily` (`CardSnapshotSlashCommand`) so users can toggle daily snapshots on any owned linked account without switching their active account.

### Changed

- **UID-Keyed `CardSnapshots` Persistence & Deduplication (`store-snapshots-by-game-uid`)**:
  - Decoupled `CardSnapshot` ownership from `HoyolabAccountId` to `GameUid` (`AppDbContext`, `CardSnapshotService`, `DailyReportDeliveryService`, `UserDashboardService`, `CardSlashCommand`, `CardSnapshotSlashCommand`, `CardSnapshotAutocompleteProvider`, `DashboardComponentInteraction`). System (`Daily`/`GameVersion`) snapshots are shared per `GameUid` (`DiscordUserId = null`), survive unlinking/re-linking, and reject `UserCustom` saves with colliding case-insensitive names; `UserCustom` snapshots remain scoped per `(GameUid, DiscordUserId)`.
  - Deduplicated HoYoLAB polling in `DailySnapshotProcessor` and `VersionSnapshotWorker` by `GameUid` with credential fallback across linked accounts sharing the same UID, while still recording `LastDailyCheckDate` and delivering independent daily reports (using system-only baseline snapshots) for every opted-in link.
  - Updated bilingual player wiki guides (`docs/wiki/Card-Stats-and-Reports.md`, `docs/wiki/Card-Stats-and-Reports-vi.md`).

## [3.1.0] - 2026-12-08

*(Accompanied by the coordinated standalone MatchTracker release **`tracker-v1.1.0`**.)*

### Upgrade & Migration Notes

- **Database Migration (`20261207161114_UseGameUidForTrackedMatches`)**: Replaces `HoyolabAccountId` and `DiscordUserId` on `TrackedMatches` with `GameUid` and `Region` (indexed by `(GameUid, MatchTimeUtc)` and `(GameUid, IsStatsIncluded, MatchTimeUtc)`), backfilling existing rows from `HoyolabAccounts` (`GameRoleId`, `Region`, including soft-deleted accounts) and cleaning up any orphaned rows without a resolvable `GameUid`. Because both `GitcgNetCord.MainApp` and `GitcgNetCord.MatchTracker` read and write `TrackedMatches`, apply the migration and upgrade both containers together to `release-v3.1.0` and `tracker-v1.1.0`:
  ```powershell
  dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp
  ```
  *(For dedicated Docker/database servers without the .NET SDK, generate an idempotent SQL script via `dotnet ef migrations script --idempotent` and apply with `psql`.)*

### Changed

- **UID-Keyed `TrackedMatches` Persistence & Deduplication (`store-tracked-matches-by-game-uid`)**:
  - Decoupled `TrackedMatches` storage from Discord user IDs and `HoyolabAccountId` UUIDs by storing `GameUid` and `Region` directly on `TrackedMatch` (`AppDbContext`, `TrackedMatchService`, `MatchTrackingProcessor`, `UserDashboardService`, `TcgTrackSlashCommand`, `DashboardComponentInteraction`, `MatchTypeAutocompleteProvider`). Re-linking a HoYoLAB account or switching Discord accounts preserves all previously tracked matches and statistics for that game UID.
  - Added position-aware deduplication (`occurrenceIndex`) in `TrackedMatchService.RecordMatchAsync` and `MatchTrackingProcessor` so multiple Discord users polling the same game UID share a single `TrackedMatch` record per match while still preserving consecutive identical matches played within the same minute and delivering notifications to every subscriber's destinations.
  - Updated `[Exclude from Stats]` / `[Restore to Stats]` authorization (`TrackedMatchService.ToggleStatsInclusionAsync`, `TcgTrackToggleComponentInteraction`) to allow any Discord user with an active (non-deleted) `HoyolabAccount` linked to the match's `GameUid`, rendering updated embeds directly from `TrackedMatch.GameUid` and `TrackedMatch.Region`.
  - Updated bilingual player wiki guides (`docs/wiki/TCG-Match-Tracking.md`, `docs/wiki/TCG-Match-Tracking-vi.md`).

## [3.0.0] - 2026-12-07

*(Accompanied by the inaugural standalone MatchTracker release **`tracker-v1.0.0`**.)*

### Breaking Changes

- **Match-Tracking Worker Extracted to Standalone `GitcgNetCord.MatchTracker` Service**:
  - Removed `MatchTrackingWorker` registration from `GitcgNetCord.MainApp` and moved periodic HoYoLAB match-polling and direct Discord REST notification delivery into a dedicated worker service (`src/GitcgNetCord.MatchTracker`), sharing domain entities, `AppDbContext`, repositories, and HoYoLAB/match-tracking services via the new `src/GitcgNetCord.Core` library.
  - Self-hosted deployments using `/tcg-track` periodic notifications MUST deploy the new `ghcr.io/pk9r/gitcg-netcord-tracker` container (`tracker-v1.0.0` / `:latest`) alongside `ghcr.io/pk9r/gitcg-netcord:release-v3.0.0`, sharing PostgreSQL, Redis, and `Discord:Token` / OpenBao configuration.
- **Aspire `17.0.1` & EF Core `11.0.0` Infrastructure Alignment**:
  - Upgraded `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` from `13.6.5` to `17.0.1` (`Npgsql.EntityFrameworkCore.PostgreSQL` `11.0.0` / EF Core 11) and `Microsoft.EntityFrameworkCore.*` packages from `10.0.14` to `11.0.0`.
  - Removed the `.WithImageTag("17.6")` pin from `builder.AddPostgres(...)` in `src/AppHost/AppHost.cs` so local Aspire orchestration uses Aspire 17's default PostgreSQL `18.3` image (`/var/lib/postgresql` volume layout; existing local PostgreSQL 17 dev volumes must be recreated or migrated).

### Upgrade & Migration Notes

- **Database Migration (`20261207120820_AddDirectMatchTrackingChannels`)**: Adds the `DiscordMatchTrackingChannels` table and the `DestinationType` column on `MatchTrackingDestinations` (backfilling existing rows to `DirectMessage` when `GuildId = 0` or `Thread` otherwise). Application startup never runs migrations automatically; apply before starting `v3.0.0` / `tracker-v1.0.0`:
  ```powershell
  dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp
  ```
  *(For dedicated Docker/database servers without the .NET SDK, generate an idempotent SQL script via `dotnet ef migrations script --idempotent` and apply with `psql`.)*
- **Dual-Service Self-Hosting**: See [`docs/wiki/Self-Hosting-and-Deployment.md`](docs/wiki/Self-Hosting-and-Deployment.md) for the updated Docker Compose setup running both `bot` (`release-v3.0.0`) and `match-tracker` (`tracker-v1.0.0`).

### Added

- **Interactive User Dashboard (`/dashboard`)**:
  - Added `/dashboard` (`DashboardModule`, `DashboardSlashCommand`, `DashboardComponentInteraction`, `UserDashboardService`, `UserDashboardComponentBuilder`) available in guilds, bot DMs, and user DMs, rendering an ephemeral Discord Components V2 hub across five switchable views: **Overview**, **Accounts**, **Snapshots & Reports**, **Match Tracking**, and **Lookup & Play**.
  - On-demand launches (`Card Stats`, `Match Stats`, `Match History`, `Live Replays`, `Quick Decode Deck`) deliver ephemeral follow-up messages with an optional `Share to Channel` button in guilds, reusing shared helpers extracted from existing slash commands while keeping all existing commands backward-compatible.
- **Standalone MatchTracker Service (`GitcgNetCord.MatchTracker` — `tracker-v1.0.0`)**:
  - Added `src/GitcgNetCord.Core` and `src/GitcgNetCord.MatchTracker` (Gateway-free `NetCord.Rest.RestClient` notification delivery, `/health` and `/alive` probes, OpenBao bootstrapping, and `SharedUtils.ServerTimeUtils`).
  - Wired `match-tracker` into `src/AppHost/AppHost.cs` with `.WithHttpHealthCheck("/health")`, added `src/GitcgNetCord.MatchTracker/Dockerfile`, and added `.github/workflows/tracker-release.yml` triggered on `tracker-v*` tags (`ghcr.io/pk9r/gitcg-netcord-tracker`).
- **Direct Match-Tracking Guild Channels (`/server match-channel`)**:
  - Added `/server match-channel add`, `remove`, and `list` (`ManageGuild` / `Administrator`) to designate regular text channels for direct match notifications; removing a channel automatically disables (`IsEnabled = false`) active subscriptions targeting it.
  - Extended `/tcg-track subscribe` and `/tcg-track unsubscribe` with an optional `channel` parameter and differentiated DM, Thread, and Direct Channel destinations in `/tcg-track destinations` and `/tcg-track enable` notices.

### Changed

- **Package & Observability Alignment**: Upgraded Aspire packages to `17.0.1`, `Microsoft.Extensions.Http.Resilience` / `ServiceDiscovery` to `11.0.1`, and `OpenTelemetry.*` packages to `1.21.0` (`Directory.Packages.props`).
- **Server Overview & Documentation**: Updated `/server overview show` to display registered direct match-tracking channels, updated bilingual `Getting-Started*.md`, `Server-Administration*.md`, and `TCG-Match-Tracking*.md` wiki guides, and updated `README.md` and `docs/wiki/Self-Hosting-and-Deployment.md` for `/dashboard`, `/server match-channel`, and dual-container `MainApp` + `MatchTracker` deployment.

## [2.3.0] - 2026-12-07

### Added

- **SkiaSharp Card Statistics Image Rendering (`/card`)**:
  - Added `format` parameter (`CardStatsOutputFormat`) to `/card` supporting `img-dashboard` *(default)*, `img-charts`, and `embed`, plus image ranking bounds (`top_win_rate_count` clamped to `1–15`, `top_use_count` clamped to `1–20`) delivered via Discord Components V2 PNG attachments (`CardSlashCommand`, `CardStatsImageCreatorCollection`).
  - Added `DashboardCardStatsImageCreator` (`GitcgSkia`) rendering a `1200px`-wide summary header, overall win-rate donut gauge, four ranked horizontal bar-chart panels with overall win-rate reference lines, emoji-style circular character head avatars (`Role.Basic.IconSmall` fallback to card icon), rectangular portrait action card art, and threshold footer.
  - Added `ChartsCardStatsImageCreator` (`GitcgSkia`) rendering a KPI header, Meta Matrix scatter quadrant plot (`UseCount` vs `WinRate` with averaged reference lines and local clustering), and dynamic Y-axis snapshot trend line/area chart backed by `CardSnapshotService.GetSnapshotsInRangeAsync` (per-interval win rates across consecutive snapshots with `>= 2` interval steps, cumulative fallback otherwise, and graceful `< 2` points notice).
  - Added shared card-statistics rendering contracts (`ICardStatsImageCreator`, `CardStatsRenderData`, `CardStatRenderItem`, `SnapshotTrendPoint`) in `GitcgSharp.Shared` and resilient mipmapped SkiaSharp icon loading/rendering helpers (`CardStatsSkiaHelpers`).

### Changed

- **Default `/card` Response Mode & Documentation**:
  - Updated `/card` without an explicit `format` argument to return the `img-dashboard` PNG image instead of text embeds; users preferring the classic three-embed text output can pass `format: embed`. *(No new EF Core database migration beyond `v2.1.0`.)*
  - Updated bilingual English and Vietnamese player wiki documentation (`docs/wiki/Card-Stats-and-Reports.md`, `docs/wiki/Card-Stats-and-Reports-vi.md`) with the new `format` choices and image ranking limits.

## [2.2.0] - 2026-12-07

### Added

- **Expanded Match-Level Analytics (`/tcg-track stats`)**:
  - Replaced the single stats embed with a 4-embed Discord response covering **Overview & Form** (current win/loss streak, best win streak, worst loss streak, recent form over the last 10 matches, and per-mode breakdown when `match_type` is unfiltered), **Your Lineups** (canonicalized, order-independent 3-character deck usage and thresholded best/lowest win rates), **Your Characters** (top 10 most-used plus thresholded best/lowest win rates), and **Matchups & Opponents** (most-faced and hardest opponent characters, most-faced opponent lineups with player win rates, and frequent head-to-head opponents with 2+ matches).
  - Added `character` filter (with `CharacterAutocompleteProvider`), `match_type` autocomplete (`MatchTypeAutocompleteProvider`), and `min_games` threshold parameter (default `"3"`, accepting integer counts or percentages such as `"10%"`) with `<= 1024`-character field bounds (`TrackedMatchService`, `TcgTrackSlashCommand`).

### Changed

- **Operator Authorization & Documentation**: Extended `RequireDevRoleAttribute` via `BotOperatorAuthorizationService` so Discord application owners, accepted team members, and configured `Discord:OperatorUserIds` / `Discord:DevRoleId` holders can execute `/update-emojis` in guilds or DMs; documented `/update-emojis` in `docs/wiki/Self-Hosting-and-Deployment.md` and `README.md`; and updated bilingual `docs/wiki/TCG-Match-Tracking*.md` guides for the 4-embed `/tcg-track stats` output. *(No new EF Core database migration beyond `v2.1.0`.)*

### Fixed

- **Emoji Sync Cache Invalidation & Rate-Limit Hardening (`/update-emojis`)**:
  - Centralized Discord Application Emoji caching in `ApplicationEmojiCacheService` and evicted both `discord:application_emojis` and `card-roles:*` `HybridCache` entries upon completing `/update-emojis`, preventing new match notifications, `/tcg-track` views, and daily reports from showing `:question:` for up to 1 hour after syncing new characters.
  - Deduplicated `HoyolabSharedUtils.UrlToEmojis` upload targets (collapsing the dual `"aligned"` URLs into a single upload), throttled concurrent downloads/uploads with `SemaphoreSlim(4, 4)` to avoid cold-start Discord rate-limit bursts, and capped completion messages within Discord's 2,000-character limit.
  - Hardened emoji dictionary construction and lookups (`ToSafeEmojiDictionary`, `GetEmojiOrFallback`) across slash commands, gateway handlers, plugins, and component interactions to prevent `KeyNotFoundException` / `ArgumentException` failures when emojis are missing or duplicated.

## [2.1.1] - 2026-12-07

### Fixed

- **TCG Match Tracking Thread Authorization (`/tcg-track`)**: Allowed active daily-report subscribers (`DiscordDailyReportThreads`) to manage `/tcg-track subscribe` and `/tcg-track unsubscribe` inside bot-created daily report threads where `thread.OwnerId` is the bot (`TcgTrackSlashCommand.CanManageThreadSubscriptionAsync`), refined the English permission denial message, and added unit test coverage in `TcgTrackCommandsTests`. *(No new EF Core database migration beyond `v2.1.0`.)*

### Changed

- **Player Wiki Documentation**: Added bilingual English/Vietnamese feature guides for `Server Administration` and `TCG Match Tracking`, restructured `Home` and `_Sidebar` navigation with cross-page language switchers, and documented bot-created daily report thread permissions in `TCG-Match-Tracking`.

## [2.1.0] - 2026-12-06

### Upgrade & Migration Notes

- **Database Migration (`20261206125324_AddTcgMatchTracking`)**: Adds match-tracking state to `HoyolabAccounts` along with `TrackedMatches` and `MatchTrackingDestinations` tables. Application startup never runs migrations automatically; apply before starting `v2.1.0`:
  ```powershell
  dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp
  ```
  *(For dedicated Docker/database servers without the .NET SDK, generate an idempotent SQL script via `dotnet ef migrations script --idempotent` and apply with `psql`.)*
- **OpenBao AppRole Authentication (Optional)**: Production deployments can switch from short-lived `OPENBAO_TOKEN` values to `OPENBAO_ROLE_ID` + `OPENBAO_SECRET_ID` (`OPENBAO_APPROLE_MOUNT` defaults to `approle`). AppRole takes precedence when both are set; static `OPENBAO_TOKEN` continues working as fallback.

### Added

- **Periodic TCG Match Tracking (`/tcg-track`)**:
  - Added `GetGcgMatchListAsync` (`event/game_record/genshin/api/gcg/matchList`) in `HoyolabHttpClientService`, `MatchTrackingWorker`, `MatchTrackingProcessor`, `MatchWindowDetector`, `MatchTypeWhitelistFilter`, and `MatchNotificationDeliveryService`.
  - Added `/tcg-track` subcommands (`enable`, `disable`, `subscribe`, `unsubscribe`, `destinations`, `stats`, `history`) and interactive `[Exclude from Stats]` / `[Restore to Stats]` notification buttons (`TcgTrackToggleComponentInteraction`).
  - Added `TrackedMatches` and `MatchTrackingDestinations` entities and EF Core migration `20261206125324_AddTcgMatchTracking`.
- **OpenBao AppRole Authentication**: Added `OPENBAO_ROLE_ID`/`VAULT_ROLE_ID`, `OPENBAO_SECRET_ID`/`VAULT_SECRET_ID`, and `OPENBAO_APPROLE_MOUNT`/`VAULT_APPROLE_MOUNT` support, incomplete-credential fail-fast guards, a 5-second `VaultClientSettings` timeout, and clearer `403` error diagnostics (`OpenBaoConfigurationExtensions`).
- **Production Health Checks & Docker `HEALTHCHECK`**: Exposed `/health` and `/alive` in all environments (`ServiceDefaults`) with a 5-second request timeout and real-time uncached readiness evaluation, plus a `HEALTHCHECK` probe in `src/GitcgNetCord.MainApp/Dockerfile`.
- **Player Wiki & Self-Hosting Guides**: Added bilingual English/Vietnamese player wiki pages under `docs/wiki/` with `.github/workflows/sync-wiki.yml`, `Database-and-Redis-Setup.md`, `Self-Hosting-and-Deployment.md`, and contributor ACI documentation (`AGENTS.md`, `docs/aci-setup.md`).

### Changed

- **Daily Snapshot Persistence**: Skipped persisting unchanged daily card snapshots to avoid redundant database writes (`skip-unchanged-daily-snapshots`).
- **Internal HTTP Container Serving**: Removed `UseHsts()` and `UseHttpsRedirection()` in `GitcgNetCord.MainApp/Program.cs` so production containers serve internal HTTP cleanly on port `8080` for Docker health checks and reverse proxies.
- **Documentation**: Updated `README.md` with `/tcg-track` commands, OpenBao AppRole variables, self-hosting wiki links, and `AGENTS.md` / `docs/aci-setup.md` references.

## [2.0.0] - 2026-11-29

### Breaking Changes

- **Runtime & Orchestration**: Upgraded target framework from `.NET 10` to `.NET 11` (`net11.0`) across all projects and Docker images (`aspnet:11.0-alpine` / `sdk:11.0-alpine`), and upgraded `.NET Aspire` to `17.0.0`.
- **Database Migration to PostgreSQL**: Replaced Redis primary data storage with PostgreSQL (`Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` / EF Core `10.0`) and added 8 EF Core migrations under `src/GitcgNetCord.MainApp/Migrations/`. Application startup does not run migrations automatically; apply them before starting `v2.0.0`:
  ```powershell
  dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp
  ```
  *(Redis remains used for `HybridCache` distributed caching.)*
- **Secret Management**: Migrated from Azure Key Vault to OpenBao / Vault KV v2 via `VaultSharp` (`OPENBAO_ADDR`/`OPENBAO_TOKEN` or `VAULT_ADDR`/`VAULT_TOKEN`, with optional namespace, mount point defaulting to `secret`, and path defaulting to `bot`). When an OpenBao endpoint and token are configured, startup fails fast if retrieval fails.
- **Slash Command Restructuring**:
  - Unified HoYoLAB account commands under `/hoyolab` (`list`, `add`, `remove`, `switch`).
  - Consolidated server administration commands under `/server` (`overview show`, `invite set|view|remove`, `cardcode add|remove|list`, `report-channel add|remove|list`).
  - Unified daily report subscriptions under `/card-snapshot report` (`subscribe`, `unsubscribe`, `list`) with direct message (DM) support.

### Added

- Periodic card statistics, daily card snapshots, game version tracking, and background reset worker (`DailySnapshotWorker`, `VersionSnapshotWorker`).
- Daily Discord thread reports, approved parent report channel management, character avatar icons, dynamic period formatting, and community report server suggestions.
- Manual daily report trigger endpoints and Scalar OpenAPI documentation in development (`Scalar.AspNetCore`).
- Server-level guild configuration (`DiscordGuildConfig`) and `/server overview show` / `/server invite` management.
- Safe HoYoLAB account removal flow with interactive confirmation, active account fallback, and historical snapshot retention (`IsDeleted`).
- Bot readiness health check (`/health` via `DiscordBotHealthCheck`) and fail-fast Discord token validation at startup.
- Deck editor / Semantic Kernel AI assistant setup, simplified deck image renderer in `GitcgSkia`, and card-code channel recognition management.
- GitHub Actions CI workflow (`.github/workflows/ci.yml`) and modernized release pipeline (`.github/workflows/docker-release.yml` with pre-release CI verification gate, Buildx GHA layer cache, OCI labels, prerelease-aware `:latest` tagging, `APP_VERSION` `InformationalVersion` embedding, and automated GitHub Release creation).
- OpenSpec specification/change workflow configuration and `scripts/optimize-agent-skills.ps1`.

### Changed

- Modernized SkiaSharp APIs (`4.154.0`) and `.NET Aspire 17.0.0` AppHost (`AspireUseCliBundle`).
- Upgraded GitHub Actions workflows to Node 24-compatible major versions.
- Removed legacy `Gitcg.NetCord.MainApp` directory and cleaned up solution workspace.

### Fixed

- Resolved SkiaSharp native Access Violation crashes on Arcane Legend cards and ensured deterministic native memory disposal.
- Aligned secondary skill value text baseline in the `genshincards` layout.
- Fixed modal text input extraction and credential sanitization during HoYoLAB account linking.
- Restored Discord bot readiness health state upon Gateway session resumption.
- Made `HoyolabAccount` navigations optional to eliminate EF Core global query filter validation warnings.
- Formatted win-rate percentages using `InvariantCulture`.
- Removed redundant `Microsoft.Extensions.DependencyInjection.Abstractions` reference (`NU1510`) and resolved `CS9113` / `CS8618` build warnings.

### Removed

- Azure Key Vault configuration integration (replaced by OpenBao KV v2).
- Retired Portainer webhook workflow (`.github/workflows/gitcgvn-portainer-webhook.yml`) and Dependabot configuration in favor of manual dependency updates.

## [1.6.1] - 2025-09-18

- Upgraded target framework to `.NET 10.0`, reorganized `Directory.Packages.props`, updated PostgreSQL handling in `AppHost.cs`, and added initial Azure Key Vault integration.

## [1.6.0] - 2025-09-18

- Switched Linux native rendering dependency to `SkiaSharp.NativeAssets.Linux.NoDependencies`.

## [1.5.1] - 2025-09-16

- Merged `dev` via PR #36 (`Genshincards` renderer updates, package upgrades, and refactoring).

## [1.5.0] - 2025-09-13

- Merged `dev` via PR #30 (TCG card features and emoji handling refactoring).

## [1.4.1] - 2025-08-27

- Updated `SkiaSharp.NativeAssets.Linux` package reference to `NoDependencies`.

## [1.4.0] - 2025-08-27

- Merged `dev` via PR #23.

## [1.3.0] - 2025-08-24

- Merged `dev` via PR #22.

## [1.2.6] - 2025-08-24

- Merged `dev` via PR #20.

## [1.2.5] - 2025-08-22

- Merged `dev` via PR #13.

## [1.2.4] - 2025-08-17

- Merged `dev` via PR #12.

## [1.2.3] - 2025-08-16

- Merged `dev` via PR #11.

## [1.2.2] - 2025-08-15

- Updated `CardSlashCommand` to display emojis for top character use counts.

## [1.2.1] - 2025-08-15

- Merged `dev` via PR #9.

## [1.2.0] - 2025-08-15

- Added card-related functionality and models for Genshin Impact TCG.

## [1.1.1] - 2025-08-13

- Fixed unknown role handling in `TcgSlashCommand`.

## [1.1.0] - 2025-08-10

- Merged `dev` via PR #6.

## [1.0.0] - 2025-08-10

- Initial `1.0.0` release (merged `dev` via PR #5).

[Unreleased]: https://github.com/pk9r/gitcg-netcord/compare/release-v4.0.1...dev
[4.0.1]: https://github.com/pk9r/gitcg-netcord/compare/release-v4.0.0...release-v4.0.1
[4.0.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v3.4.0...release-v4.0.0
[3.4.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v3.3.0...release-v3.4.0
[3.3.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v3.2.0...release-v3.3.0
[3.2.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v3.1.0...release-v3.2.0
[3.1.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v3.0.0...release-v3.1.0
[3.0.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v2.3.0...release-v3.0.0
[2.3.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v2.2.0...release-v2.3.0
[2.2.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v2.1.1...release-v2.2.0
[2.1.1]: https://github.com/pk9r/gitcg-netcord/compare/release-v2.1.0...release-v2.1.1
[2.1.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v2.0.0...release-v2.1.0
[2.0.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.6.1...release-v2.0.0
[1.6.1]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.6.0...release-v1.6.1
[1.6.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.5.1...release-v1.6.0
[1.5.1]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.5.0...release-v1.5.1
[1.5.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.4.1...release-v1.5.0
[1.4.1]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.4.0...release-v1.4.1
[1.4.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.3.0...release-v1.4.0
[1.3.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.2.6...release-v1.3.0
[1.2.6]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.2.5...release-v1.2.6
[1.2.5]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.2.4...release-v1.2.5
[1.2.4]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.2.3...release-v1.2.4
[1.2.3]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.2.2...release-v1.2.3
[1.2.2]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.2.1...release-v1.2.2
[1.2.1]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.2.0...release-v1.2.1
[1.2.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.1.1...release-v1.2.0
[1.1.1]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.1.0...release-v1.1.1
[1.1.0]: https://github.com/pk9r/gitcg-netcord/compare/release-v1.0.0...release-v1.1.0
[1.0.0]: https://github.com/pk9r/gitcg-netcord/releases/tag/release-v1.0.0
