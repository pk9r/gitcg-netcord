# Design

## Context

See `proposal.md` for motivation and scope. On `dev`, `feat(deck-scanner)` (#102, PR #108) already provides:
- `src/GitcgSharp.Shared/DeckScanning/` — contracts and `DeckImageScannerOptions` (`FingerprintCacheTtl` default 1 day, `MaxConcurrentArtworkDownloads` default 6).
- `src/GitcgSkia/DeckScanning/CardFingerprintIndexService.cs` — computes a catalog signature from `(descriptorVersion | innerCropRatio | sorted RoleCard IDs | sorted ActionCard IDs)` and calls `HybridCache.GetOrCreateAsync(...)` with `Expiration = options.FingerprintCacheTtl` and `LocalCacheExpiration = TimeSpan.FromHours(1)`.
- `src/GitcgNetCord.MainApp/Infrastructure/DeckScanning/HoyolabDeckCatalogAdapters.cs` — `HoyolabDeckCatalogProvider` and `HoyolabDeckCodeEncoder`.
- `src/GitcgNetCord.MainApp/Commands/Slash/DeckScanSlashCommand.cs`, `ScanDeckImageMessageCommand.cs`, and `CardCodeGatewayHandler.cs`.
- `src/GitcgNetCord.MainApp/Program.cs` — exits early in `RunSeedAsync` when `--seed` is supplied, and configures `AddHybridCache()`, Redis distributed cache, and `AddAppServices(isHeadless)`.

Current gap: `CardFingerprintIndexService.BuildSingleEntryAsync` skips any card whose artwork fails to download/decode and returns `null`, yet `BuildIndexAsync` still returns the partial `CardFingerprintIndex` to `HybridCache.GetOrCreateAsync`, which caches the incomplete index for the full 24 hours. In addition, nothing triggers index construction until the first Discord user invokes a scan.

## Goals / Non-Goals

**Goals:**
- Warm the shared fingerprint index once in the background after `MainApp` starts without affecting `/health` or Discord gateway startup.
- Prevent partial fingerprint indexes (missing any role or action card) from being cached for the full `FingerprintCacheTtl` in `HybridCache`/Redis so transient HoYoLAB errors self-heal automatically.
- Keep architectural layers clean across `GitcgSharp.Shared`, `GitcgSkia`, and `GitcgNetCord.MainApp` with deterministic SkiaSharp native resource disposal.
- Validate the published Alpine Linux `MainApp` container (`src/GitcgNetCord.MainApp/Dockerfile`) with real PNG/JPEG/WebP deck exports and Redis before cutting `release-v4.1.0`.

**Non-Goals:**
- No feature flags / runtime kill switches (rollback uses Docker tag `release-v4.0.1`).
- No periodic background refresh loop beyond the single startup warmup (catalog updates continue to self-refresh lazily via the catalog signature hash).
- No changes to `DeckImageScannerOptions` defaults, `CardCodeGatewayHandler` behavior, `MatchTracker`, `InternalApi`, Aspire `AppHost`, or PostgreSQL schema/migrations.
- No runtime database migrations anywhere in startup or background workers.

## Decisions

### 1. Bypass long-term `HybridCache` persistence on partial builds
- **Approach**: In `CardFingerprintIndexService.GetOrBuildAsync`, check the existing cache entry first (or inspect the built index before writing). Refactor `BuildEntriesAsync` to report both built fingerprints and failed/skipped count (`ExpectedCount` vs `BuiltCount`).
  - When `isComplete == true` (`roleFingerprints.Count == catalog.RoleCards.Count && actionFingerprints.Count == catalog.ActionCards.Count`): write to `HybridCache` via `SetAsync` with `Expiration = options.FingerprintCacheTtl` and `LocalCacheExpiration = TimeSpan.FromHours(1)`.
  - Configure `HybridCacheOptions.MaximumPayloadBytes = 8 * 1024 * 1024` in `MainApp`'s `AddHybridCache(...)` because the serialized 642-card fingerprint index (~2.6 MiB JSON with Base64 RGB thumbnails) exceeds `HybridCache`'s default `1 MiB` limit (`1048576` bytes).
  - When `isComplete == false` (and at least 1 role & 1 action fingerprint succeeded): log `Warning` with expected vs built counts for roles and actions, and **return the index without writing it for `FingerprintCacheTtl`** (no long-term Redis persistence; next request/warmup retries cleanly).
  - Alternatively considered: caching partial indexes with a shorter TTL (e.g., 5 minutes) via `SetAsync`. Rejected as default unless needed under heavy load because `HybridCache.GetOrCreateAsync` cannot vary `HybridCacheEntryOptions` per factory return value without extra `SetAsync` bookkeeping, and skipping long-term write guarantees immediate recovery on the next scan.
  - Note: keep `HybridCache.GetOrCreateAsync` out of the write path when deciding conditionally so a partial build can never accidentally be stored with the 1-day TTL. Ensure `SemaphoreSlim` (`throttle`) and every decoded `SKBitmap` in `BuildSingleEntryAsync` remain deterministically disposed on both success and cancellation.
- **Alternative considered**: Throwing an exception when any single card fails. Rejected because a single permanently broken/empty HoYoLAB icon URI would otherwise break all deck scanning instead of degrading gracefully while alerting via logs.
- **Note on `HybridCache` probing**: In .NET `HybridCache`, reading without populating can be done via `TryGetAsync` (or a small read-only `GetOrCreateAsync` sentinel / `IDistributedCache`? Better: verify exact `Microsoft.Extensions.Caching.Hybrid` API version in `Directory.Packages.props` during implementation — if `HybridCache` does not expose `TryGetAsync` in the installed version, use `SetAsync` only on complete builds and `RemoveAsync` on partial builds after `GetOrCreateAsync`, OR read `IMemoryCache`/Redis via a clean wrapper).

### 2. Layer-separated, single-shot `DeckFingerprintWarmupWorker`
- **Layer separation**:
  - `GitcgSkia`: `CardFingerprintIndexService` owns descriptor extraction, partial-build detection, and `HybridCache` persistence.
  - `GitcgNetCord.MainApp`: `Infrastructure/DeckFingerprintWarmupWorker.cs` (`BackgroundService`) orchestrates startup warmup using `IDeckCardCatalogProvider` and `CardFingerprintIndexService`, registered via `services.AddHostedService<DeckFingerprintWarmupWorker>()` in `Extensions.AddAppServices`.
- **Execution behavior**:
  - Runs once in `ExecuteAsync(CancellationToken stoppingToken)` after yielding (`await Task.Yield()` or direct async invocation so `StartAsync` returns immediately without blocking `/health` or NetCord gateway login).
  - Calls `catalogProvider.GetCatalogAsync("en-us", stoppingToken)` — sufficient for all languages because `CardFingerprintIndexService.ComputeCatalogSignature` hashes sorted card IDs only, not localized names.
  - Wraps execution in `try/catch (Exception ex) when (ex is not OperationCanceledException)` to log `Warning` and exit cleanly on transient errors; rethrows/exits cleanly on `OperationCanceledException` when shutting down.
  - Measures elapsed duration with `Stopwatch.StartNew()` and logs role/action counts and completion status.
  - Because `MainAppHost.RunAsync` branches into `RunSeedAsync` before calling `Build(args)`, `--seed` never starts `DeckFingerprintWarmupWorker`.
- **Alternative considered**: Periodic `PeriodicTimer` refresh every 12 hours. Rejected to keep scope minimal; startup warmup + lazy signature-based rebuild already covers cold starts and game patches.

### 3. Two-PR release workflow (`release-v4.1.0`)
- **PR 1 → `dev`**: Implements `CardFingerprintIndexService` partial-cache guard, `DeckFingerprintWarmupWorker`, and scoped xUnit tests (`GitcgSkia.Tests`, `GitcgNetCord.MainApp.Tests`).
- **Docker Alpine smoke test** (between PR 1 merge and tagging): Build `src/GitcgNetCord.MainApp/Dockerfile` locally (`gitcg-netcord:v4.1.0-smoke`), run alongside Redis, verify `/health`, warmup logs, Redis cache hit across restart, real PNG/JPEG/WebP deck exports (Dynamic Skin + Arcane Legend), and non-deck rejection + `docker stats` memory profile.
- **PR 2 (`release/v4.1.0` from `dev` → `main`)**: Updates `CHANGELOG.md` (`[4.1.0]`) and bilingual wiki (`Deck-and-Card-Lookup*.md`, `Server-Administration*.md`, `Home*.md`), passes full Release CI build & test suite.
- **Release & auto-sync**: Pushing tag `release-v4.1.0` on `main` triggers `.github/workflows/docker-release.yml` (runs `ci.yml` verify, publishes `ghcr.io/pk9r/gitcg-netcord:release-v4.1.0` and `:latest`, creates GitHub Release). Merging `docs/wiki/**` into `main` triggers `.github/workflows/sync-wiki.yml`.

### 4. Production Deployment & Rollback Plan
- **Deploy (`MainApp` only)**:
  ```bash
  docker compose pull mainapp
  docker compose up -d mainapp
  docker compose logs -f --tail=100 mainapp
  ```
- **No database migration step** (`MatchTracker` remains on `tracker-v2.0.0`, `InternalApi` remains on `internal-api-v1.0.0`).
- **Post-deploy verification**: Confirm `healthy` status, warmup completion log, `/deck-scan` + `Scan Deck Image` appearance and execution, text-code precedence in `cardcode` channels, non-deck `🔍` → `❌` handling without stack traces, and 24-hour RAM/CPU monitoring.
- **Rollback**: Pin `MainApp` image back to `ghcr.io/pk9r/gitcg-netcord:release-v4.0.1`, run `docker compose pull mainapp && docker compose up -d mainapp`. No DB or sibling service rollback required.

## Risks / Trade-offs

- **[Single permanently broken HoYoLAB card icon prevents long-term caching]** → If an official card consistently lacks/fails its icon URI, every scan/warmup would skip caching and repeatedly re-download artwork. Mitigation: monitor warmup logs during Alpine smoke test and first 24 hours on prod; if a permanent HoYoLAB icon gap is observed in practice, either exclude entries with empty/known-broken URIs or add a short negative/partial TTL (e.g., 5 min) in a follow-up fix.
- **[Cold startup bursts HoYoLAB CDN requests]** → Downloading all role + action card artworks with `MaxConcurrentArtworkDownloads = 6` runs concurrently with bot startup. Mitigation: concurrency is already bounded at 6 via `SemaphoreSlim`, and warmup is skipped on Redis cache hit across restarts.
- **[Non-deck images in busy `cardcode` channels receive `❌` reaction]** → Existing approved spec behavior from #102. Mitigation: post-deploy monitoring and wiki updates explaining auto-scan and text-code precedence; rollback to `release-v4.0.1` remains immediate if disruptive.
- **[Alpine `libSkiaSharp.so` codec differences for WebP/JPEG]** → Not yet heavily tested outside unit tests. Mitigation: mandatory Docker Alpine + Redis smoke test with real PNG/JPEG/WebP exports prior to tagging `release-v4.1.0`.
- **[Unrelated uncommitted files in working tree]** → `.gitignore` and `scripts/tournament-test/` exist locally. Mitigation: stage explicit paths only when committing PR 1 and PR 2.
