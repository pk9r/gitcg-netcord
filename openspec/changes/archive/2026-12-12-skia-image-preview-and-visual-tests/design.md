# Design

## Context

See [proposal.md](proposal.md) for motivation. Currently `src/GitcgSkia` contains five independent SkiaSharp image creators (`SimplestDeckImageCreator`, `GameBackgroundDeckImageCreator`, `GenshincardsDeckImageCreator`, `DashboardCardStatsImageCreator`, `ChartsCardStatsImageCreator`) wired only through `AddGitcgSkia()` and `ImageCacheService(HttpClient, HybridCache)`. Neither Discord (`NetCord`) nor EF Core is required by `GitcgSkia`, yet developers currently lack a standalone visual inspection harness and automated visual regression suite.

## Goals / Non-Goals

**Goals:**
- Provide a single-command offline preview CLI (`tools/GitcgSkia.Preview`) that generates PNGs and an HTML gallery (`index.html`) for all five image creators and edge cases.
- Support optional `--live` deck sharing code previews in `tools/GitcgSkia.Preview` via `HoyolabHttpClientService.DecodeCardCodeAsync` with local disk sprite caching.
- Share deterministic offline fixtures and synthetic icon generation between `tools/GitcgSkia.Preview` and `tests/GitcgSkia.Tests` without duplicating code or polluting `src/GitcgSkia`.
- Verify visual output in `tests/GitcgSkia.Tests` against checked-in golden PNG baselines with cross-platform pixel-diff tolerances, outputting `actual.png` and `diff.png` into `TestResults/` on failure.
- Ensure every `SKBitmap`, `SKCanvas`, `SKPaint`, `SKFont`, `SKData`, and `Stream` created by the fixture generator, preview CLI, and pixel-diff helper is deterministically disposed (`using` / `await using`).

**Non-Goals:**
- Changing production rendering layouts, fonts, or image algorithms in `src/GitcgSkia`.
- Adding Discord bot commands, Blazor preview pages in `MainApp`, PostgreSQL/Redis dependencies, or Aspire AppHost resources.
- Supporting live HoYoLAB user-authenticated `CardStats` fetching in the preview CLI (stats previews use deterministic fixture JSON).

## Decisions

### 1. Standalone Console Tool (`tools/GitcgSkia.Preview`) instead of a `MainApp` Dev Endpoint
- **Choice**: Create `tools/GitcgSkia.Preview/GitcgSkia.Preview.csproj` (`OutputType=Exe`, `net11.0`) added to `GitcgNetCord.slnx` under `/tools/`.
- **Rationale**: `MainApp` enforces Discord configuration validation (`ValidateDiscordConfiguration()`), PostgreSQL, and Redis on startup. A standalone CLI referencing `GitcgSkia`, `GitcgSharp.Shared`, and `HoyolabHttpClient` with in-memory `HybridCache` boots in milliseconds with zero external services. Because it is not a hosted Aspire service, no changes to `AppHost` or `ServiceDefaults` are required.
- **Alternative considered**: Adding `/dev/preview` Blazor page in `MainApp`. Rejected because booting `MainApp` still requires Postgres, Redis, and Discord config.

### 2. Shared Fixtures & Synthetic Icon Generator in `tools/GitcgSkia.Preview` Reused by `tests/GitcgSkia.Tests`
- **Choice**: Place deterministic fixture builders (`DeckRenderFixtures`, `CardStatsRenderFixtures`) and `SyntheticIconHttpMessageHandler` in `tools/GitcgSkia.Preview` (in a clean `Fixtures/` namespace) and reference `tools/GitcgSkia.Preview/GitcgSkia.Preview.csproj` from `tests/GitcgSkia.Tests`.
- **Rationale**: Avoids creating a second auxiliary library project in `GitcgNetCord.slnx` while preventing duplicate fixture/mock code between the CLI and xUnit tests. `src/GitcgSkia` remains strictly production code.
- **Synthetic Icon Design**: `SyntheticIconHttpMessageHandler` parses the requested URI (e.g., `role_*`, `action_*`, `char_*`, `broken`, `corrupt`) and draws deterministic 256×384 / 128×128 PNGs with distinct background colors, borders, diagonal stripes, and short text labels using `SKBitmap`, `SKCanvas`, `SKPaint`, `SKFont`, and `SKTypeface` (all wrapped in `using`). URLs containing `broken` return `404`; URLs containing `corrupt` return invalid bytes `[1, 2, 3, 4]` to preserve fault-tolerance coverage.

### 3. Live Mode with Disk-Cached HTTP Handler (`--live <sharing-code>`)
- **Choice**: When `--live` is specified with a sharing code, `GitcgSkia.Preview` registers `HoyolabHttpClient` and wraps `ImageCacheService`'s `HttpClient` in a `DiskCachingHttpMessageHandler` storing downloaded CDN PNGs under `%LOCALAPPDATA%/gitcg-skia-preview/cache` (or `~/.cache/gitcg-skia-preview` on Linux/macOS, overridable via `--cache-dir`).
- **Rationale**: `HoyolabHttpClientService.DecodeCardCodeAsync` calls `https://sg-act-public-api.hoyolab.com/event/cardsquare/decode_card_code` anonymously without user cookies. Disk caching makes repeated layout tweaks instant without re-downloading HoYoLAB CDN assets.

### 4. Tolerant SkiaSharp Pixel-Diff Comparer & Golden Baselines
- **Choice**: Implement `VisualRegressionAssert` in `tests/GitcgSkia.Tests` using `SkiaSharp` (`SKBitmap.Decode` normalized to `SKColorType.Rgba8888` / `SKAlphaType.Unpremul` or `Premul` consistently) without adding third-party snapshot NuGet packages.
- **Comparison metrics**:
  1. Exact width/height match is mandatory (fails immediately on dimension mismatch).
  2. For each pixel `(x, y)`, compute `max(|dR|, |dG|, |dB|, |dA|)`. A pixel counts as *changed* if its max channel delta exceeds `perChannelTolerance` (default `8` out of `255`).
  3. Assert `changedPixelRatio <= maxChangedPixelRatio` (default `0.005` = `0.5%`, accommodating subtle Windows vs. `ubuntu-latest` Skia anti-aliasing differences on text/curves while catching any layout shift, missing icon, wrong color, or truncation break).
- **Failure Diagnostics & Baseline Updates**:
  - On mismatch, write `<Scenario>.actual.png` and `<Scenario>.diff.png` (highlighting changed pixels in bright magenta over dimmed actual output) into `TestResults/visual-diffs/` (picked up automatically by `.github/workflows/ci.yml` artifact upload).
  - When `UPDATE_GOLDEN_IMAGES=1` is set, overwrite the checked-in `tests/GitcgSkia.Tests/GoldenImages/<Scenario>.png` file instead of failing.
  - Note: Initial golden PNGs will be generated cleanly and verified across Windows and Linux CI tolerances.

### 5. SkiaSharp Memory & Lifetime Discipline
- Every `SKBitmap`, `SKCanvas`, `SKPaint`, `SKFont`, `SKData`, and `SKImage` allocated in `SyntheticIconHttpMessageHandler` and `VisualRegressionAssert` MUST be scoped with `using`.
- `Stream` objects returned by `ICardStatsImageCreator.CreateImageAsync` / `IDeckImageCreationService.CreateImageAsync` MUST be consumed with `await using`.

## Risks / Trade-offs

- **[Cross-platform font rasterization drift between Windows and `ubuntu-latest`]** → Mitigation: Bundled TTF fonts in `src/GitcgSkia/assets/fonts/` already eliminate missing-font fallback differences; the pixel-diff comparer uses a small per-channel tolerance (`8/255`) and changed-pixel percentage budget (`0.5%`), plus CI uploads `actual.png` and `diff.png` on failure so thresholds or Linux-generated baselines can be tuned if needed.
- **[Synthetic icons hide real CDN aspect-ratio edge cases]** → Mitigation: Synthetic icons use realistic aspect ratios (`128x128` for character heads/icons, `140x240` for portrait card art) plus `GitcgSkia.Preview --live <code >` allows inspecting real HoYoLAB card sprites at any time.
- **[Golden PNG binary size in git]** → Mitigation: Keep fixture scenarios focused (~8–10 golden PNGs covering all 5 creators and key edge cases) so repository growth remains modest (~1–3 MB total).
