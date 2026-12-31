# Proposal

## Why

The shared SkiaSharp deck image scanner (`feat(deck-scanner)`, #102) is merged on `dev` and validated on test decks, and we want to release it to production first as **`release-v4.1.0`** (`MainApp` only). Before cutting the release tag, two production-readiness gaps remain: the first `/deck-scan` after startup or cold Redis pays the full HoYoLAB artwork download cost lazily, and `CardFingerprintIndexService` currently caches partial fingerprint indexes for the full 24-hour TTL even when individual card artwork downloads fail. In addition, the Alpine Linux container image has not yet been smoke-tested with real PNG/JPEG/WebP deck exports against Redis, and the bilingual wiki / changelog are not yet updated for `v4.1.0`.

## What Changes

- **Background Fingerprint Warmup (`MainApp`)**:
  - Add a non-blocking, single-shot `DeckFingerprintWarmupWorker : BackgroundService` registered in `AddAppServices` (skipped during `--seed` CLI mode, since `--seed` exits before building the web host).
  - Warm the shared `en-us` catalog fingerprint index once after startup without blocking `/health` or Discord login; log a warning and fall back to lazy build on the first real scan if warmup fails.
- **Partial Fingerprint Cache Protection (`GitcgSkia`)**:
  - Update `CardFingerprintIndexService` so an index built with one or more failed/skipped role or action card artworks is **never** persisted for the full `FingerprintCacheTtl` (default 1 day) in `HybridCache`/Redis. Log a clear warning with missing counts so subsequent scans/restarts retry and rebuild a complete index.
- **Pre-Release Verification & Documentation (`release-v4.1.0`)**:
  - Run a Docker Alpine (`src/GitcgNetCord.MainApp/Dockerfile`) + Redis smoke test covering warmup, Redis cache reuse across container restarts, real PNG/JPEG/WebP exported decks (including gold Dynamic Skin and Arcane Legend borders), and non-deck rejection.
  - Ship via **2 PRs**: PR 1 into `dev` (warmup worker + partial cache guard + xUnit tests), then PR 2 `release/v4.1.0` (`CHANGELOG.md` `[4.1.0]` + bilingual wiki updates) from `dev` to `main`.
  - Release all three existing deck-scanning entry points (`/deck-scan`, `Scan Deck Image` message context menu, and auto-scan in registered `DiscordCardCodeChannel`s and child threads) with no new feature flags and existing `DeckImageScannerOptions` defaults unchanged.
- **Production Infrastructure & Rollback Scope**:
  - **No new databases, caches, NuGet packages, EF Core migrations, or Aspire `AppHost` resources required.** Reuses existing `HybridCache`/Redis and HoYoLAB HTTP clients.
  - Only the `MainApp` container is updated on production (`docker compose pull && docker compose up -d mainapp`). `GitcgNetCord.MatchTracker` (`tracker-v2.0.0`), `GitcgNetCord.InternalApi` (`internal-api-v1.0.0`), and PostgreSQL remain untouched.
  - Rollback strategy: revert `MainApp` image tag to `release-v4.0.1`.

## Capabilities

### New Capabilities

*(None — extends the existing `deck-image-scanning` capability.)*

### Modified Capabilities

- `deck-image-scanning`: Add requirements for non-blocking startup fingerprint index warmup and preventing long-term caching of partial fingerprint indexes when card artwork downloads/decodes fail.

## Impact

- `src/GitcgSkia/DeckScanning/CardFingerprintIndexService.cs`: Track completeness during index construction and prevent long-term `HybridCache`/Redis persistence on partial builds.
- `src/GitcgNetCord.MainApp/Infrastructure/DeckFingerprintWarmupWorker.cs` *(new)* and `src/GitcgNetCord.MainApp/Extensions/Extensions.cs`: Add and register single-shot background warmup worker.
- `tests/GitcgSkia.Tests/DeckImageScannerTests.cs` & `tests/GitcgNetCord.MainApp.Tests/DeckImageScanningIntegrationTests.cs`: Add unit tests for partial-index cache protection, warmup success, warmup failure isolation, and cancellation.
- `CHANGELOG.md` and `docs/wiki/` (`Deck-and-Card-Lookup*.md`, `Server-Administration*.md`, `Home*.md`): Document `v4.1.0` release notes and player/admin usage (auto-synced to GitHub Wiki on push to `main` via `.github/workflows/sync-wiki.yml`).
- Unrelated uncommitted workspace files (`.gitignore` and `scripts/tournament-test/`) remain excluded from all PRs.
- Infrastructure: No new Aspire resources, no EF Core migrations, no `MatchTracker`/`InternalApi` releases required.
