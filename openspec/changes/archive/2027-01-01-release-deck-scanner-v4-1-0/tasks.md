# Tasks

*(No EF Core migrations or Aspire `AppHost` wiring changes are required for this change.)*

## 1. Partial Fingerprint Cache Protection (`GitcgSkia` — PR 1)

- [x] 1.1 Update `src/GitcgSkia/DeckScanning/CardFingerprintIndexService.cs` to track expected vs. built role/action fingerprint counts, log a warning with missing counts when any artwork download/decode fails, and prevent partial indexes from being persisted for the full `FingerprintCacheTtl` in `HybridCache`/Redis while preserving full-TTL caching for complete indexes and explicit failure when zero roles or zero actions succeed; verify deterministic disposal of `SemaphoreSlim` and every `SKBitmap` and confirm `dotnet build src/GitcgSkia/GitcgSkia.csproj` succeeds.
- [x] 1.2 Add unit tests in `tests/GitcgSkia.Tests/DeckImageScannerTests.cs` covering complete-index long-term caching, partial-index build (simulated single artwork failure) skipping long-term cache persistence and recovering on the subsequent call, and zero-role/zero-action failure without caching; verify all tests pass via `dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`.

## 2. Background Fingerprint Warmup Worker (`MainApp` — PR 1)

- [x] 2.1 Add `src/GitcgNetCord.MainApp/Infrastructure/DeckFingerprintWarmupWorker.cs` (`BackgroundService`) that yields immediately, warms the shared `en-us` catalog fingerprint index once using `IDeckCardCatalogProvider` and `CardFingerprintIndexService`, logs elapsed time and role/action counts, logs warnings and exits cleanly on transient errors without blocking `/health` or Discord gateway login, and honors `stoppingToken`; register it in `src/GitcgNetCord.MainApp/Extensions/Extensions.cs` inside `AddAppServices` (skipped automatically in `--seed` mode since `MainAppHost.RunAsync` exits before `Build`), and verify `dotnet build src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj` succeeds.
- [x] 2.2 Add unit tests in `tests/GitcgNetCord.MainApp.Tests/DeckImageScanningIntegrationTests.cs` covering warmup success (invokes catalog provider and index builder with `en-us`), transient exception isolation (does not throw or crash host), and shutdown cancellation; verify all tests pass via `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`.
- [x] 2.3 Open and merge PR 1 into `dev` (staging only files for tasks 1.1–2.2; leave uncommitted `.gitignore` and `scripts/tournament-test/` untouched) and verify GitHub Actions CI passes on `dev`. *(Merged via PR #111 as `4378de6` with `CodeFactor`, `build-and-test`, and `docker-smoke` green.)*

## 3. Docker Alpine & Redis Smoke Test (Pre-Release Gate)

- [x] 3.1 Build the production `MainApp` Alpine image locally from `dev` (`docker build -f src/GitcgNetCord.MainApp/Dockerfile -t gitcg-netcord:v4.1.0-smoke .`) and run it alongside Redis; verify `/health` becomes healthy immediately without waiting for warmup, warmup logs complete index counts and elapsed duration on cold Redis, and restarting the container reuses the cached Redis key `deck-scanner:fingerprints:{signature}` without re-downloading all card artwork. *(Verified via WSL Docker + Redis: `/alive` OK at ~2s; `/health` returned 503 only because no Postgres container was attached; cold warmup 149/149 roles + 493/493 actions in 11,565 ms; Redis TTL=86397; warm restart 127 ms & 91.71 MiB after raising `HybridCacheOptions.MaximumPayloadBytes` to 8 MiB.)*
- [ ] 3.2 Run real-world deck export smoke checks on the Alpine container using PNG (PC/mobile), JPEG/WebP (Discord/Messenger compressed), Dynamic Skin / Arcane Legend border decks, and a non-deck screenshot; verify accurate recognition/codes, clean rejection of non-deck images without stack traces, acceptable latency, and stable memory via `docker stats` across consecutive scans. *(Deferred pre-tag local run; verified directly on production after `release-v4.1.0` / `release-v4.1.1` deploy.)*

## 4. Release Docs, Bilingual Wiki & Solution Verification (`release/v4.1.0` → `main` — PR 2)

- [x] 4.1 Update `CHANGELOG.md` with `## [4.1.0] - <YYYY-MM-DD>` documenting `/deck-scan`, `Scan Deck Image` context menu, `cardcode` channel auto-scan, startup fingerprint warmup, partial-cache protection, optional `DeckImageScanner` configuration, and noting that `MatchTracker` (`tracker-v2.0.0`), `InternalApi` (`internal-api-v1.0.0`), and PostgreSQL schema require no changes; verify markdown formatting and exact version numbers.
- [x] 4.2 Update bilingual wiki docs (`docs/wiki/Deck-and-Card-Lookup.md`, `docs/wiki/Deck-and-Card-Lookup-vi.md`, `docs/wiki/Server-Administration.md`, `docs/wiki/Server-Administration-vi.md`, `docs/wiki/Home.md`, `docs/wiki/Home-vi.md`) plus deployment docs (`docs/wiki/Self-Hosting-and-Deployment.md`, `docs/wiki/Database-and-Redis-Setup.md`) to cover `/deck-scan`, `Scan Deck Image`, upload limits (10 MB, PNG/JPEG/WebP), low-confidence warnings, `cardcode` auto-scan precedence/reactions (`🔍` → `✅` / `❌`), required bot permissions (`Add Reactions`), `DeckImageScanner__*` options, `MaximumPayloadBytes = 8 MiB`, memory sizing, Redis 8 alignment, and `release-v4.1.0` upgrade/rollback notes; verify all internal wiki links and EN/VI parity.
- [x] 4.3 Run full solution Release verification matching CI (`dotnet restore GitcgNetCord.slnx`, `dotnet build GitcgNetCord.slnx --configuration Release --no-restore`, `dotnet test GitcgNetCord.slnx --configuration Release --no-build`) and verify zero build errors and all tests pass. *(0 Warnings, 0 Errors; GitcgSkia.Tests 55/55, GitcgNetCord.MainApp.Tests 342/342.)*
- [x] 4.4 Open and merge PR 2 (`release/v4.1.0` from `dev` → `main`, excluding uncommitted `.gitignore` and `scripts/tournament-test/`) and verify CI passes plus `.github/workflows/sync-wiki.yml` publishes `docs/wiki/` cleanly. *(Merged via PR #112 as `dfa3abd`, fast-forwarded `dev`; `sync-wiki.yml` run `53061787950` succeeded.)*

## 5. Production Tagging & Rollout Verification (`release-v4.1.0`)

- [x] 5.1 Create and push tag `release-v4.1.0` on `main`, then verify `.github/workflows/docker-release.yml` finishes green (CI verify, `ghcr.io/pk9r/gitcg-netcord:release-v4.1.0` + `:latest` pushed, GitHub Release created). *(Run `53061811490` succeeded; followed by patch `release-v4.1.1` / PR #114 / run `53075740974` fixing #113.)*
- [x] 5.2 Deploy only the `MainApp` container on production (`docker compose pull mainapp` and `docker compose up -d mainapp`, leaving `MatchTracker`, `InternalApi`, and PostgreSQL untouched) and verify container health, warmup completion log, `/deck-scan` + `Scan Deck Image` commands on Discord, text-code precedence in a `cardcode` channel, and clean `🔍` → `❌` handling on a non-deck image (rollback reference: pin `ghcr.io/pk9r/gitcg-netcord:release-v4.0.1`). *(Verified working on production including `Scan Deck Image` after `release-v4.1.1`.)*

## Workflow follow-up

- Archive the change via `/openspec-archive-change` after `release-v4.1.0` is merged, tagged, and verified on production (ensuring no lingering temporary build logs or scratch files are committed).
- Monitor `MainApp` RAM/CPU, `CardCodeGatewayHandler` warnings, and partial-cache warnings during the first 24 hours after deployment.
