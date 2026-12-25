## Why

Players frequently share Genshin Impact Genius Invokation TCG decks using the in-game **Export Deck** image (*Casket of Tomes -> Preview Deck -> Share -> Save*) rather than the 68-character sharing code. Today `MainApp` only detects text sharing codes (`[A-Za-z0-9+\/]{68}`) in `CardCodeGatewayHandler` and `/deck`, forcing players and tournament participants to manually copy or transcribe codes. Adding a shared pure-.NET SkiaSharp deck image scanner enables both `MainApp` and future `tournament/*` branches to convert exported deck images into validated 33-card decks and 68-character sharing codes automatically.

Tracking issue: #102.

## What Changes

- Add a shared **Deck Image Scanner** service and contracts (`IDeckImageScannerService`, descriptor/index types, calibrated `1200x1630` layout specification) inside `GitcgSkia` (with abstractions in `GitcgSharp.Shared`), reusing existing `SkiaSharp` `4.154.0`, `ImageCacheService`, `HoyolabCardRoleService`, `HoyolabCardActionService`, and `HoyolabHttpClientService.EncodeCardCodeAsync`.
- Build a **border-invariant perceptual matching pipeline** that crops inward (~8–10%) to ignore standard, gold Dynamic Skin, and blue Arcane Legend borders, then matches normalized RGB color + gradient (dHash/Sobel) descriptors against HoYoLAB card artwork cached in `HybridCache`/Redis so new card patches auto-refresh without manual dataset maintenance.
- Keep an extension interface (`IDeckImageScanFallback`) so an optional AI Vision fallback (via the existing Semantic Kernel / OpenAI connector) can be added later without changing callers.
- Integrate into `MainApp`:
  - Extend `CardCodeGatewayHandler` to auto-scan image attachments in registered `DiscordCardCodeChannel`s (and threads under them) when no 68-character sharing code is present in message content.
  - Add `/deck scan` slash command (accepting an image attachment) and optional Message Context Menu action (`Scan Deck Image`).
  - Enforce upload guardrails (allowed MIME types: `image/png`, `image/jpeg`, `image/webp`; max size 10 MB; max decoded dimensions) and render confidence warnings on low-confidence slots.
- **No new databases, external services, or NuGet packages required.** Existing `HybridCache`/Redis stores the version-keyed card fingerprint index. Aspire `AppHost` wiring remains unchanged.

## Capabilities

### New Capabilities
- `deck-image-scanning`: Parse in-game exported `1200x1630` (and aspect-ratio-preserving resized) Genius Invokation TCG deck images into 3 role cards, 30 action cards, a 68-character sharing code, and per-slot confidence scores with border-invariant HoYoLAB artwork matching and upload safety limits.

### Modified Capabilities
- `cardcode-channel-management`: Extend registered cardcode channel behavior so messages containing an image attachment without a 68-character sharing code are automatically scanned, validated, and answered with the rendered deck preview, sharing code, and any low-confidence slot warnings.

## Impact

- `src/GitcgSharp.Shared/`: New scanner abstraction contracts, request/result DTOs, and layout descriptor types.
- `src/GitcgSkia/`: New SkiaSharp layout slicer, perceptual descriptor extractor, `HybridCache`-backed card fingerprint index, and `DeckImageScannerService` registered via `AddGitcgSkia()`.
- `src/GitcgNetCord.MainApp/`: `CardCodeGatewayHandler` attachment handling, `/deck scan` subcommand (or sibling command in `CardCodeModule`), optional Message Context Menu command, and Discord English UI output.
- `tests/GitcgSkia.Tests/` & `tests/GitcgNetCord.MainApp.Tests/`: Unit tests covering coordinate slicing, border-invariant matching, invalid attachment guardrails, cardcode attachment fallback, and deterministic native object disposal.
- Infrastructure: Reuses existing `HybridCache`/Redis and HoYoLAB HTTP client; no EF Core migrations, no new Aspire resources, and no new package dependencies.
