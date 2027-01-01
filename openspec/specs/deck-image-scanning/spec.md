# deck-image-scanning Specification

## Purpose

Parses in-game exported Genius Invokation TCG deck images into 3 role cards, 30 action cards, a 68-character sharing code, and per-slot confidence scores using border-invariant SkiaSharp perceptual matching with upload safety guardrails and deterministic native resource disposal.

## Requirements

### Requirement: Calibrated in-game deck export layout slicing
The system SHALL slice in-game exported Genius Invokation TCG deck images (*Casket of Tomes -> Preview Deck -> Share -> Save*) using pure geometric coordinates normalized to the calibrated `1200x1630` canvas so parsing works identically across all game languages (VI, EN, JP, CN, KR).

#### Scenario: Standard 1200x1630 exported image
- **WHEN** a valid `1200x1630` exported deck PNG image is supplied
- **THEN** the scanner extracts 3 role card regions (`144x240`, `18 px` gap at `Y=176..415`, `X=350, 512, 674`) and 30 action card regions (`5x6` grid, `96x160`, `18 px` gap at `X=251, 365, 479, 593, 707, 821` and `Y=519, 697, 875, 1053, 1231`).

#### Scenario: Aspect-ratio-preserving resized or compressed image
- **WHEN** an exported deck image has been resized or recompressed by Discord/Messenger while preserving the `1200:1630` aspect ratio within a configurable tolerance
- **THEN** the scanner normalizes the image to `1200x1630` using deterministic SkiaSharp scaling before extracting all 33 card slots.

#### Scenario: Unsupported aspect ratio or non-export screenshot
- **WHEN** an uploaded image does not match the supported `1200:1630` aspect ratio tolerance
- **THEN** the scanner returns a structured unsupported-layout failure without throwing an unhandled exception or guessing random cards.

### Requirement: Border-invariant perceptual card matching
The system SHALL match each extracted card slot against cached official HoYoLAB card artwork using an inward-cropped artwork region (~8-10% margin on all sides) so standard borders, gold Dynamic Skin borders, and blue Arcane Legend borders do not degrade recognition accuracy.

#### Scenario: Deck containing Dynamic Skin and Arcane Legend borders
- **WHEN** an exported deck image includes gold Dynamic Skin frames and silver-blue Arcane Legend frames
- **THEN** the scanner crops out the outer borders, computes a combined normalized RGB color descriptor and gradient/edge hash (dHash/Sobel), and matches role slots exclusively against role card fingerprints and action slots exclusively against action card fingerprints.

#### Scenario: Similar dark-background support cards
- **WHEN** a deck contains visually similar silhouette/archway support cards
- **THEN** the combined color + gradient descriptor ranks the exact matching card ID above visually similar alternatives and reports both top score and confidence margin.

#### Scenario: Automatic fingerprint index refresh on game card updates
- **WHEN** HoYoLAB returns new role or action cards (changing the card catalog signature/count or cached version)
- **THEN** the fingerprint index rebuilds automatically and updates `HybridCache`/Redis without requiring manual dataset commits.

### Requirement: Sharing code generation and confidence reporting
The system SHALL return the matched 3 role card IDs, 30 action card IDs, the encoded 68-character sharing code (via `EncodeCardCodeAsync`), and per-slot confidence scores, flagging any slot below the configured confidence threshold.

#### Scenario: High-confidence deck scan
- **WHEN** all 33 slots meet or exceed the configured confidence threshold
- **THEN** the result marks `NeedsReview = false`, includes the 68-character sharing code, and validates cleanly as a playable deck.

#### Scenario: Low-confidence slot warning
- **WHEN** one or more slots score below the configured confidence threshold or have a narrow top-1/top-2 margin
- **THEN** the result marks `NeedsReview = true`, lists the 1-based slot positions and candidate card IDs, and surfaces an English warning message in Discord responses so the user or referee can verify and correct before locking a deck.

### Requirement: Upload safety guardrails and deterministic disposal
The system SHALL reject unsafe or unsupported attachments before decoding and deterministically dispose all SkiaSharp native resources (`SKBitmap`, `SKCanvas`, `SKImage`, `SKPaint`, `SKCodec`).

#### Scenario: Oversized or unsupported MIME type attachment
- **WHEN** a user supplies an attachment exceeding 10 MB, with a MIME type other than `image/png`, `image/jpeg`, or `image/webp`, or exceeding maximum safe decode dimensions
- **THEN** the scanner rejects the input with a clear English error message without loading the full image into memory.

#### Scenario: Native resource cleanup on success and failure
- **WHEN** scanning completes normally or fails mid-pipeline (corrupt bytes, timeout, cancellation)
- **THEN** all allocated SkiaSharp native objects are deterministically disposed before the method returns.

### Requirement: Discord `/deck-scan` and Context Menu access controls
The system SHALL expose `/deck-scan` (accepting an image attachment and optional style/language options, keeping `/deck` unchanged) and the `Scan Deck Image` Message Context Menu command using English user-facing UI text and ComponentsV2 responses.

#### Scenario: User scans deck image via `/deck-scan`
- **WHEN** a user executes `/deck-scan` with a valid exported deck image attachment
- **THEN** the bot scans the image, replies with the rendered deck preview (`GitcgSkia`), the 68-character sharing code, a copy-code button, and any low-confidence slot warnings in English.

#### Scenario: User invokes Message Context Menu on a message with or without an image attachment
- **WHEN** a user invokes `Scan Deck Image` on a message in Guild, Bot DM, or DM context
- **THEN** the bot always replies ephemerally in English using ComponentsV2 — displaying up to 4 scanned deck previews (falling back to `MessageSnapshots` if needed) or stating that no supported deck image attachment was found.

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
