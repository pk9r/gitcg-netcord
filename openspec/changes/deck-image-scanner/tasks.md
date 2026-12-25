## 1. Core Contracts & Configuration

- [ ] 1.1 Define `IDeckImageScannerService`, `IDeckImageScanFallback`, `DeckImageLayoutSpec` (with calibrated `1200x1630` preset), `DeckImageScanResult`, `DeckSlotScanMatch`, `DeckScanCandidate`, and `DeckScanFailureReason` in `src/GitcgSharp.Shared/DeckScanning/`.
- [ ] 1.2 Add `DeckImageScannerOptions` (`MaxFileSizeBytes`, `MaxDimensionPx`, `AspectRatioTolerance`, `InnerCropRatio`, `ConfidenceThreshold`, `MinScoreMargin`, `MaxConcurrentArtworkDownloads`) and bind it in DI configuration.
- [ ] 1.3 Define a catalog/encoder abstraction so `GitcgSkia` can obtain role/action metadata and encode matched card IDs without taking a direct project dependency on `HoyolabHttpClient` (if keeping existing project boundaries clean).

*(Note: No EF Core migrations or Aspire `AppHost` changes are required for this change.)*

## 2. SkiaSharp Slicing, Descriptor & Matching Engine (`src/GitcgSkia`)

- [ ] 2.1 Implement `DeckImageSlicer` with `SKCodec` pre-decode dimension checks, `1200:1630` aspect-ratio normalization, slot coordinate extraction (3 role + 30 action), and ~9% inward border-invariant crop, ensuring deterministic `using` disposal of all `SKCodec`/`SKBitmap`/`SKCanvas`/`SKImage`/`SKPaint` objects.
- [ ] 2.2 Implement `CardArtworkDescriptorExtractor` producing normalized RGB thumbnail + grayscale gradient dHash descriptors using zero/low-allocation span access (`GetPixelSpan()`).
- [ ] 2.3 Implement `CardFingerprintIndexService` backed by `HybridCache`/Redis, keyed by catalog signature (role/action IDs + descriptor version), using bounded concurrency via `ImageCacheService` and `System.Text.Json` serialization.
- [ ] 2.4 Implement `DeckImageScannerService` orchestrating safety guardrails, slicing, role/action catalog scoring, top-1/top-2 margin confidence evaluation, optional `IDeckImageScanFallback` hook, and sharing code encoding.
- [ ] 2.5 Register scanner services and options in `src/GitcgSkia/Extensions/ServiceCollectionExtensions.cs` (`AddGitcgSkia()`).

## 3. `MainApp` Discord Bot Integration (`src/GitcgNetCord.MainApp`)

- [ ] 3.1 Wire the HoYoLAB catalog adapter (`HoyolabCardRoleService`, `HoyolabCardActionService`, `HoyolabHttpClientService.EncodeCardCodeAsync`) and `DeckImageScannerOptions` in `MainApp` DI registration.
- [ ] 3.2 Extend `CardCodeGatewayHandler` to scan supported image attachments in registered `DiscordCardCodeChannel`s (and their child threads) only when no valid 68-character sharing code is present in message/snapshot content, enforcing attachment limits and clean reaction transitions (`🔍` -> `✅` or `❌`).
- [ ] 3.3 Add `/deck scan` slash command (accepting image attachment, optional `SharingDecodeType`, and language) replying with rendered deck preview, 68-character sharing code, copy-code button, and English low-confidence slot warnings.
- [ ] 3.4 Add `Scan Deck Image` Message Context Menu command handling missing/unsupported attachments ephemerally in English.

## 4. Verification & Unit Tests

- [ ] 4.1 Add test fixtures (including both `1200x1630` layouts with gold Dynamic Skin and blue Arcane Legend borders) under `tests/GitcgSkia.Tests/` and write unit tests for `DeckImageSlicer`, aspect-ratio resizing, unsupported-layout rejection, MIME/size/dimension guardrails, descriptor matching accuracy, and confidence margin flagging.
- [ ] 4.2 Add unit tests in `tests/GitcgNetCord.MainApp.Tests/` covering `CardCodeGatewayHandler` (text-code precedence, image-only auto-scan, non-deck image rejection, unregistered channel ignore, oversized attachment rejection) and `/deck scan` warning formatting.
- [ ] 4.3 Run scoped xUnit test suites and confirm all pass:
  - `dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`
  - `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`
- [ ] 4.4 Optionally capture latency/allocation baseline on a `1200x1630` scan with `dotnet-diag` (`analyzing-dotnet-performance`) if scanning latency exceeds ~300 ms.
