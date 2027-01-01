## ADDED Requirements

### Requirement: Non-blocking startup fingerprint index warmup
The system SHALL trigger a single best-effort background warmup of the shared card fingerprint index when the bot host starts, without blocking health endpoints, Discord gateway login, or command registration.

#### Scenario: Cold cache startup succeeds
- **WHEN** `MainApp` starts with an empty or expired fingerprint cache and HoYoLAB catalog/artwork endpoints respond normally
- **THEN** the background warmup fetches the catalog (using the shared `en-us` catalog signature), builds the fingerprint index, populates `HybridCache`/Redis, and logs completion with role/action counts and elapsed duration while `/health` remains immediately responsive.

#### Scenario: Warm Redis cache on startup
- **WHEN** `MainApp` starts and a valid complete fingerprint index for the current catalog signature already exists in Redis
- **THEN** the background warmup reuses the cached index without re-downloading all card artworks from HoYoLAB.

#### Scenario: HoYoLAB or Redis failure during warmup
- **WHEN** fetching the catalog, downloading artwork, or accessing Redis fails during startup warmup
- **THEN** the warmup logs a warning and exits cleanly without crashing the host or degrading `/health`, and the first subsequent scan request lazily attempts to build the index.

#### Scenario: Host shutdown cancels warmup cleanly
- **WHEN** the host begins shutting down while warmup is still downloading or processing card artwork
- **THEN** the warmup honors cancellation, releases all allocated SkiaSharp native objects, and exits without unhandled exceptions.

#### Scenario: CLI `--seed` mode skips warmup
- **WHEN** `MainApp` is invoked with `--seed`
- **THEN** the fingerprint warmup worker is not started.

### Requirement: Partial fingerprint index cache protection
The system SHALL NOT persist a fingerprint index for the long-term `FingerprintCacheTtl` duration when one or more role or action card artworks fail to download or decode during index construction.

#### Scenario: One or more artworks fail transiently during build
- **WHEN** building the fingerprint index encounters a missing icon URI, HTTP error, or decode error for at least one role or action card
- **THEN** the system logs a warning reporting the skipped/missing role and action card counts, does NOT cache the partial index in `HybridCache`/Redis for the full `FingerprintCacheTtl` (default 1 day), and allows subsequent builds to retry until a complete index is built.

#### Scenario: Complete index is built successfully
- **WHEN** all role and action cards in the catalog snapshot are fingerprinted successfully
- **THEN** the system stores the complete fingerprint index in `HybridCache`/Redis using the configured `FingerprintCacheTtl` (default 1 day) and local cache expiration (1 hour).

#### Scenario: All artworks fail for either roles or actions
- **WHEN** zero role card fingerprints or zero action card fingerprints can be built
- **THEN** the system fails index construction with an explicit error and writes nothing to `HybridCache`/Redis.
