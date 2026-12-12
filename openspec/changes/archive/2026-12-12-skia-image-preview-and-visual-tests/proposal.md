# Proposal

## Why

Testing and visually inspecting Skia-generated bot images in `src/GitcgSkia` currently requires running the full Discord bot (PostgreSQL, Redis, Discord Gateway/token), invoking slash commands in Discord, and checking attachments manually. Existing unit tests in `tests/GitcgSkia.Tests/` only mock card artwork with solid-color squares and verify that `CreateImageAsync` returns a decodable PNG of expected dimensions, leaving visual layout, typography, truncation, border, and alignment regressions undetected.

## What Changes

- Add a standalone console preview tool (`tools/GitcgSkia.Preview`) that renders all five `GitcgSkia` image creators (`SimplestDeckImageCreator`, `GameBackgroundDeckImageCreator`, `GenshincardsDeckImageCreator`, `DashboardCardStatsImageCreator`, `ChartsCardStatsImageCreator`) plus edge-case scenarios without requiring PostgreSQL, Redis, Aspire AppHost, or Discord credentials.
- Generate an interactive/self-contained HTML gallery (`index.html`) alongside rendered PNGs in the preview output directory for immediate local visual inspection, with filter flags (`--creator`, `--out`, `--open`) and an optional `--live` mode for real deck sharing codes (via `HoyolabHttpClientService.DecodeCardCodeAsync` and local disk sprite caching).
- Introduce deterministic offline fixture datasets and a SkiaSharp-based synthetic card icon generator (rendering distinct element colors, borders, and card names/IDs rather than uniform solid-color squares) shared between the preview tool and `tests/GitcgSkia.Tests`.
- Add tolerant golden-image visual regression tests in `tests/GitcgSkia.Tests` using a SkiaSharp pixel-diff comparator with configurable per-channel and changed-pixel thresholds (resilient to minor anti-aliasing differences between Windows and `ubuntu-latest` CI), writing `actual.png` and `diff.png` to `TestResults/` on failure and supporting `UPDATE_GOLDEN_IMAGES=1` to refresh baselines.
- Add contributor documentation (outside `docs/wiki/`) explaining how to run local previews and update golden baselines.

## Capabilities

### New Capabilities
- `skia-image-preview`: Standalone offline/live image preview CLI with HTML gallery output and deterministic golden-baseline visual regression verification for all `GitcgSkia` image creators.

### Modified Capabilities
<!-- None: existing rendering behavior of deck-image-rendering and card-stats-image-rendering remains unchanged. -->

## Impact

- **New project**: `tools/GitcgSkia.Preview/GitcgSkia.Preview.csproj` added to `GitcgNetCord.slnx` (references `GitcgSkia`, `GitcgSharp.Shared`, `HoyolabHttpClient`).
- **Tests**: `tests/GitcgSkia.Tests/` gains shared fixture builders, synthetic icon handler, SkiaSharp pixel-diff helper, golden baseline PNGs, and visual regression test cases.
- **Infrastructure**: None. No new databases, Redis instances, Discord configurations, or Aspire AppHost resources are required; the preview CLI and tests run standalone with in-memory `HybridCache` (plus optional local disk cache under the user/output directory in `--live` mode).
- **CI (`.github/workflows/ci.yml`)**: Automatically builds and runs the new project/tests and uploads failure `actual.png` / `diff.png` artifacts via the existing `TestResults/` artifact step.
