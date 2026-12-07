# Proposal

## Why

The `/card` command currently returns three plain text Discord embeds with character emojis and no visual representation for action cards or performance trends. Rendering `/card` statistics as SkiaSharp images with card art, ranked bar charts, and analytical plots makes win-rate and usage insights much easier to read and share at a glance while preserving an option for the classic embed output.

## What Changes

- Add a `format` parameter to the `/card` slash command (enum with `[SlashCommandChoice]` values) supporting three output modes:
  - `img-dashboard` *(default)*: Visual summary header with overall win-rate donut gauge and four ranked horizontal bar-chart panels (Best Win Rate, Lowest Win Rate with overall win-rate reference line, Top Used Characters, Top Used Actions) displaying card icons/art.
  - `img-charts`: Analytics-focused visual containing KPI summary, a Meta Matrix scatter/quadrant plot (`UseCount` vs `WinRate` across used characters with mini character avatars), and a time-series line/area trend chart derived from recorded `CardSnapshots` within the selected period (falling back gracefully when fewer than two snapshots exist).
  - `embed`: Preserves the existing three-embed text response for quick copying and backward compatibility.
- Introduce SkiaSharp card-statistics rendering abstractions and creators (`DashboardCardStatsImageCreator` and `ChartsCardStatsImageCreator`) in `GitcgSharp.Shared` and `GitcgSkia`, reusing `ImageCacheService` for card icon loading/caching.
- Extend `CardSlashCommand` to pass card image URLs (from `GcgCardList.Data.CardList`) and in-range snapshot series (from `CardSnapshotService`) to the selected renderer, sending rendered PNGs via Discord Components V2 (`MediaGalleryProperties` + `attachment://`), while keeping error and zero-game notices as lightweight embeds.
- **BREAKING (Default Behavior)**: Executing `/card` without specifying `format` will now return the `img-dashboard` PNG image instead of text embeds; users requiring text embeds can pass `format: embed`.

## Capabilities

### New Capabilities
- `card-stats-image-rendering`: Visual SkiaSharp rendering of Genius Invokation TCG card statistics into PNG image streams, supporting Dashboard (donut gauge, card icons, ranked horizontal bar charts) and Charts (scatter quadrant matrix and snapshot time-series trend line) layouts.

### Modified Capabilities
- `card-periodic-stats`: Update the `/card` command display requirement so it supports selectable output formats (`img-dashboard` default, `img-charts`, and `embed`) while preserving English UI copy, culture-invariant formatting, and embed error/empty-period responses.

## Impact

- **No new infrastructure required**: Reuses existing `ImageCacheService` (`HybridCache`), `CardSnapshotService` (PostgreSQL `CardSnapshots`), and `SkiaSharp` embedded assets/fonts without adding databases, caches, or Aspire AppHost resources.
- **Affected Projects**:
  - `src/GitcgSharp.Shared`: Card statistics rendering input models and creator interface(s).
  - `src/GitcgSkia`: Dashboard and Charts image creators, Skia drawing helpers, and DI registration (`AddGitcgSkia`).
  - `src/GitcgNetCord.MainApp`: `CardStatsOutputFormat` enum, `CardSlashCommand`, `CardSnapshotService` range query helper, DI wiring, and bilingual player wiki docs (`docs/wiki/Card-Stats-and-Reports*.md`).
  - `tests/GitcgSkia.Tests` & `tests/GitcgNetCord.MainApp.Tests`: Skia image rendering, native disposal safety, snapshot series extraction, and `/card` command format routing/clamping tests.
