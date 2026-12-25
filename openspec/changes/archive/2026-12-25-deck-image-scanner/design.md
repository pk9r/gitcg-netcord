## Context

`MainApp` currently parses 68-character Genius Invokation TCG sharing codes in `src/GitcgNetCord.MainApp/GatewayHandlers/CardCodeGatewayHandler.cs` and `src/GitcgNetCord.MainApp/Commands/Slash/DeckSlashCommand.cs`, backed by `HoyolabDecoder` and `DeckImageCreatorCollection` (`GitcgSkia`). No image recognition, OCR, QR decoding, or Vision code exists anywhere in `src/` today.

Two real Vietnamese-client exported deck samples (`1200x1630`, 24-bit RGB PNG, background `RGB(219, 213, 206)`) were measured pixel-by-pixel and confirmed to share identical slot rectangles:
- **3 Role cards** (`144x240`, `18 px` horizontal gap): `Y=176..415`, `X=350, 512, 674`.
- **30 Action cards** (`5x6` grid, `96x160`, `18 px` horizontal and vertical gaps): `X=251, 365, 479, 593, 707, 821`, `Y=519, 697, 875, 1053, 1231`.
- Both card classes follow a `3:5` (`0.60`) aspect ratio, matching HoYoLAB card artwork (`300x514` ≈ `0.584` in `ImageCacheService`).
- Exported artwork is free of HP/dice/title overlays, though cards may display **gold Dynamic Skin borders** or **silver-blue Arcane Legend borders**.

## Goals / Non-Goals

**Goals:**
- Provide a single reusable scanner library shared by `MainApp` and future `tournament/*` release branches (especially `GitcgNetCord.Tournament`).
- Achieve near-100% accuracy on standard and aspect-ratio-preserving resized in-game exported deck images without external native dependencies (no OpenCV/Tesseract) or per-image AI cost.
- Automatically stay current when HoYoverse releases new GITCG card expansions by building fingerprints from existing cached HoYoLAB metadata/artwork.
- Keep `MainApp` and `GitcgSkia` memory-safe with deterministic disposal of every SkiaSharp object.

**Non-Goals:**
- Supporting arbitrary angled camera photos of monitors, heavily cropped partial screenshots, or custom community card layouts in this phase (leave an optional `IDeckImageScanFallback` interface for future AI Vision fallback via Semantic Kernel/OpenAI).
- Reading the bottom-left `UID` / `@username` watermark via OCR.
- Introducing any new database tables, migrations, Aspire AppHost resources, or NuGet packages.

## Decisions

### 1. Layering and Project Placement
- **`src/GitcgSharp.Shared/DeckScanning/`** (Domain & abstractions):
  - `IDeckImageScannerService`
  - `IDeckImageScanFallback` (optional pluggable fallback; default no-op registration)
  - `DeckImageLayoutSpec` (calibrated `1200x1630` coordinates, aspect ratio tolerance, inward crop fraction)
  - `DeckImageScanResult`, `DeckSlotScanMatch`, `DeckScanCandidate`, `DeckScanFailureReason`
- **`src/GitcgSkia/DeckScanning/`** (Service / SkiaSharp CV logic):
  - `DeckImageSlicer`: aspect-ratio check, optional resize to `1200x1630`, inward artwork crop (`~9%` margin on each edge to strip standard, gold Dynamic, and blue Arcane borders).
  - `CardArtworkDescriptorExtractor`: downsamples cropped artwork into a compact fixed thumbnail (e.g., `24x40` RGB + `9x8` grayscale horizontal gradient dHash) and computes normalized vectors / Hamming distance.
  - `CardFingerprintIndexService`: builds/caches role & action descriptor lists keyed by a SHA-256 signature of `(roleIds, actionIds, descriptorVersion)` in `HybridCache`/Redis, fetching missing artwork via `ImageCacheService`.
  - `DeckImageScannerService`: orchestrates download-byte validation, slicing, descriptor scoring (role slots vs role catalog, action slots vs action catalog), confidence margin calculation, optional fallback invocation, and encoding via `HoyolabHttpClientService.EncodeCardCodeAsync` (wrapped via callback/provider so `GitcgSkia` stays decoupled from `HoyolabHttpClient` if desired).
  - Registered via `AddGitcgSkia()` in `src/GitcgSkia/Extensions/ServiceCollectionExtensions.cs`.
- **`src/GitcgNetCord.MainApp/`** (NetCord handlers & commands):
  - `CardCodeGatewayHandler`: after regex text scan yields 0 valid codes, checks message attachments (and `MessageSnapshots` attachments if present) against upload guardrails and invokes `IDeckImageScannerService`.
  - `DeckSlashCommand` / `CardCodeModule`: add `/deck scan` subcommand and optional Message Context Menu command (`Scan Deck Image`).
  - All user-facing Discord messages, embeds, field labels, and warnings remain in English.

### 2. Why Pure-.NET SkiaSharp Perceptual Matching Over AI Vision or External CV
- **Local SkiaSharp** (`4.154.0`) is already referenced and deployed with Linux native assets (`SkiaSharp.NativeAssets.Linux.NoDependencies`).
- **Auto-updating**: Unlike archived community tools (e.g., `jogerj/genshin-tcg-cbir`), indexing directly from HoYoLAB API metadata + `ImageCacheService` avoids manual CSV/image maintenance per patch.
- **Border invariance**: Cropping inward ~9% removes gold Dynamic and blue Arcane borders so a single official base artwork icon matches every border variant.
- **Combined color + gradient descriptor**: Pure grayscale dHash can confuse palette-swapped cards, while pure color histogram can confuse similar dark-archway support silhouettes (observed in both sample exports). Combining normalized RGB thumbnail similarity (cosine / L2) with gradient dHash cleanly separates both cases.
- **Confidence & extensibility**: Exposing `TopScore`, `MarginToSecond`, and `NeedsReview` lets both `MainApp` (warning badge) and `Tournament` (mandatory player confirmation before locking a deck) handle ambiguous slots safely.

### 3. Upload Guardrails & Memory / SkiaSharp Lifetimes
- Validate **before** decoding:
  - Content-Type in `{ image/png, image/jpeg, image/webp }`.
  - Stream/file length `<= 10 MB`.
  - Use `SKCodec.Create(stream)` to inspect `Info.Width` and `Info.Height` before allocating full bitmap memory; reject images exceeding safe max bounds (e.g., `> 4096 px` on either side or `> 16 MP`).
- Wrap every `SKCodec`, `SKBitmap`, `SKCanvas`, `SKImage`, `SKPaint`, and `SKData` in `using` blocks so native memory is freed deterministically even on exceptions or cancellation.
- Slice and compute slot descriptors sequentially or with bounded scratch buffers rather than retaining 33 simultaneous full-size `SKBitmap` copies.
- When optimizing hot paths (`CardArtworkDescriptorExtractor` pixel span reading and batch fingerprint scoring), prefer `GetPixelSpan()` / `ReadOnlySpan<byte>` to minimize GC allocations; profile with `dotnet-diag` (`analyzing-dotnet-performance`) if scanning latency exceeds ~300 ms on reference hardware.
- Serialize fingerprint index JSON caches with `System.Text.Json` (leveraging .NET 11 metadata accessors such as typed `GetTypeInfo<T>()` if using source-gen/options helpers).

### 4. Infrastructure & Aspire Integration
- **No changes** required to `src/AppHost/AppHost.cs` or `ServiceDefaults`: the scanner runs in-process inside `MainApp` (and later `GitcgNetCord.Tournament`) using the existing `HybridCache` / Redis connection and existing `HoyolabHttpClient` + `ImageCacheService`.
- Configure options via `DeckImageScannerOptions` (`MaxFileSizeBytes`, `MaxDimensionPx`, `AspectRatioTolerance`, `InnerCropRatio`, `ConfidenceThreshold`, `MinScoreMargin`, `MaxConcurrentArtworkDownloads`).

## Risks / Trade-offs

- **[Risk] Dynamic/animated skin artwork slightly differs in hue or highlights from base HoYoLAB card icon** -> *Mitigation:* Use inward artwork crop plus combined color + gradient descriptor, and calibrate thresholds against real sample decks containing Dynamic & Arcane cards. Flag low-confidence slots for user confirmation rather than silently submitting wrong IDs.
- **[Risk] Cold-start fingerprint build downloads many card artworks** -> *Mitigation:* Bound concurrent downloads (`MaxConcurrentArtworkDownloads`, e.g. 6), reuse `ImageCacheService`'s 1-day `HybridCache` entries, and persist the compact serialized fingerprint index in `HybridCache`/Redis so restarts are instant.
- **[Risk] Non-standard mobile export aspect ratios or screenshots with letterbox bars** -> *Mitigation:* Reject cleanly with `UnsupportedLayout` in phase 1 and calibrate additional `DeckImageLayoutSpec` presets when mobile sample exports are provided.
- **[Risk] Heavy CPU spikes from spam attachments in public cardcode channels** -> *Mitigation:* Skip scanning whenever a valid text sharing code exists, enforce attachment size/MIME guards, and bound per-message scan count (e.g. max 4 images per message).

## Open Questions

- Collect 1–2 mobile exported deck images (if resolution/aspect ratio differs from `1200x1630`) to verify whether an additional `DeckImageLayoutSpec` preset is needed.
- Store sanitized test fixture deck images (or cropped/minimal synthetic fixtures) in `tests/GitcgSkia.Tests/` during implementation to avoid external temp paths.
