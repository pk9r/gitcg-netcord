# Design

## Context

See `proposal.md` for motivation and `specs/` for behavioral requirements. Currently, `CardSlashCommand` in `src/GitcgNetCord.MainApp/Commands/Slash/CardSlashCommand.cs` computes `PeriodicStatsResult` via `ICardStatsCalculator` from `GcgCardList.Data` and optional `CardSnapshot` bounds, then renders three Discord embeds using application emojis. Meanwhile, `GitcgSkia` already provides `ImageCacheService` (backed by `HybridCache` with 1-day TTL), embedded fonts (`Roboto`, `NotoSans`, `Anton`, `Bahnschrift`) via `SkAssetsUtils`, and SkiaSharp image creators for `/deck` (`Simplest`, `GameBackground`, `Genshincards`) wrapped in `IDeckImageCreationService` from `GitcgSharp.Shared` and delivered through NetCord Components V2 (`MediaGalleryProperties` + `attachment://...`).

## Goals / Non-Goals

**Goals:**
- Render `/card` statistics into crisp PNG streams in two selectable visual styles (`img-dashboard` default and `img-charts`) while keeping `embed` as an explicit format choice.
- Maintain strict project separation: `GitcgSharp.Shared` defines rendering contracts/DTOs, `GitcgSkia` implements SkiaSharp rendering and asset caching, and `GitcgNetCord.MainApp` orchestrates HoYoLAB/DB data mapping and Discord responses.
- Guarantee deterministic disposal of all SkiaSharp native objects (`SKBitmap`, `SKCanvas`, `SKImage`, `SKPaint`, `SKFont`, `SKPath`, `SKTypeface`, `SKData`) and culture-invariant percentage formatting (`0.00%` via `CultureInfo.InvariantCulture`).
- Query existing `CardSnapshots` with `AsNoTracking()` for the `img-charts` time-series trend without modifying database schemas or requiring EF Core migrations.

**Non-Goals:**
- Modifying `DailyReportDeliveryService` or `/tcg-track stats` embeds (out of scope for this change).
- Introducing new external charting libraries, Aspire AppHost resources, Redis/PostgreSQL schema changes, or EF Core migrations.
- Changing `embed` output structure when `format: embed` is explicitly selected.

## Decisions

### 1. Shared Rendering Contracts & Layer Separation
- **Decision**: Define `ICardStatsImageCreator`, `CardStatsRenderData`, `CardStatRenderItem`, and `SnapshotTrendPoint` in `src/GitcgSharp.Shared/ImageCreators/CardStats/Abstractions/`. Place `DashboardCardStatsImageCreator` and `ChartsCardStatsImageCreator` in `src/GitcgSkia/ImageCreators/CardStats/Dashboard/` and `.../Charts/`, register them in `AddGitcgSkia()`, and group them in `CardStatsImageCreatorCollection` inside `MainApp` (mirroring `DeckImageCreatorCollection`).
- **Rationale**: Keeps `GitcgSkia` independent of `GitcgNetCord.MainApp` entities (`CardSnapshot`, `PeriodicStatsResult`) and avoids bloating `CardDeltaStat` with UI-only fields while still supplying `Icon`/`Image` URLs from `GcgCardList.Data.CardList`.
- **Alternative Considered**: Passing `GcgCardList.Data` and `CardSnapshot` directly into `GitcgSkia`. Rejected because it would couple `GitcgSkia` to `MainApp` database entities and EF Core models.

### 2. Slash Command Enum & Output Routing (`CardStatsOutputFormat`)
- **Decision**: Introduce `CardStatsOutputFormat` in `src/GitcgNetCord.MainApp/Enums/CardStatsOutputFormat.cs` with `[SlashCommandChoice]` names:
  - `ImageDashboard` (`"img-dashboard"`, default)
  - `ImageCharts` (`"img-charts"`)
  - `Embed` (`"embed"`)
- **Rationale**: Mirrors `SharingDecodeType` on `/deck`. Error states and `TotalGames == 0` continue returning lightweight Discord embeds before image rendering runs. For image modes, skip `GetApplicationEmojisAsync` completely to save a Discord REST call, and send the PNG via `MessageFlags.IsComponentsV2` (`ComponentContainerProperties` + `MediaGalleryProperties` referencing `attachment://card-stats.png`).
- **Alternative Considered**: Separate slash subcommands (`/card dashboard`, `/card charts`). Rejected to preserve `/card` top-level ergonomics and keep `version`, `from`, `to`, and `min_use_count` parameters unified.

### 3. Dashboard Layout (`img-dashboard`)
- **Decision**: Render a fixed-width (`1200px`) dark-themed PNG canvas whose height scales dynamically with the clamped row counts (`topWinRateCount` clamped to `1..15`, `topUseCount` clamped to `1..20`), using larger relative typography and icons so inline Discord chat previews remain legible without zooming:
  - **Header Card** (`160px` height): Player `Nickname`, `UID`, `Time Period`, `Total Games`, `Total Wins (OverallWinRate)` on the left; an **Overall Win-Rate Donut/Ring Gauge** (`SKPathBuilder.AddArc`) on the right showing win vs loss segments and centered percentage.
  - **2x2 Panel Grid**:
    - Top row: **Best Win Rate** (left) & **Lowest Win Rate** (right). Each row (`66px` even height) draws a crisp circular character head avatar (`52x52`), `18px` bold card name, horizontal win-rate bar (`0%..100%`), a vertical dashed reference line marking `OverallWinRate`, and right-aligned `15.5px` `XX.XX% (W/G)`.
    - Bottom row: **Top Used Characters** (left, circular `52x52` character head avatar, bar scaled relative to `max(UseCount)`, showing `UseCount` and `%` pick share) & **Top Used Actions** (right, displaying **portrait rectangular action card art (`38x64`, preserving `~7:12` aspect ratio)** inside `74px` even-height rows and `UseCount`).
  - **Footer**: Filter threshold explanation matching the existing embed footer in English.
- **Rationale**: Keeping canvas width at `1200px` while boosting icon (`52x52` / `38x64`) and font (`15.5–18px`) sizes maximizes relative size inside Discord's ~`520px` inline preview while preserving rectangular action card art.

### 4. Analytical Charts Layout (`img-charts`)
- **Decision**: Render an analytics canvas (`1200x980` fixed layout) containing:
  - **KPI Strip**: `Nickname`, `UID`, `Time Period`, `Total Games`, `Total Wins`, `Overall Win Rate`, and qualifying character count.
  - **Meta Matrix (Scatter Quadrant Plot)**: Uses `PeriodicStatsResult.UsedCharacters` (capped to top 30 by `UseCount` for legibility). X-axis maps `UseCount` (`0..maxUse`), Y-axis maps `WinRate` (`0%..100%`). Dashed quadrant dividers sit at average `UseCount` and `OverallWinRate` with concise inline reference labels (`Avg Use: ...` and `Overall: XX.XX%`), alongside quadrant names (`Core Carries`, `Hidden Gems`, `Comfort Picks`, `Niche / Testing`). Compact circular character head avatars (`38x38` with crisp contrast ring borders) are placed directly at their plotted points using tight local collision micro-offsets (`minSeparation = 28px`, bounded near the true point) without drawing tether line segments or anchor dots.
  - **Period Trend (Line / Area Chart)**: Uses `IReadOnlyList<SnapshotTrendPoint>` fetched via `CardSnapshotService.GetSnapshotsInRangeAsync(...)` (`AsNoTracking()`, ordered ascending by `CreatedAt`). When `endSnapshot == null`, a live point (`"Present"`) is appended when live `TotalGames` differs from the final snapshot. When at least two consecutive non-zero game intervals `(prev -> curr)` exist, `BuildSnapshotTrendPoints` computes per-interval win rates `(curr.TotalWins - prev.TotalWins) / (curr.TotalGames - prev.TotalGames)` so daily/milestone swings stand out clearly without being flattened by large cumulative game totals; if fewer than two intervals exist, it falls back to cumulative period deltas. `DrawTrendPanel` auto-scales the Y-axis around the plotted points' `[minWinRate, maxWinRate]` and `OverallWinRate` (with `±5%` padding and a `10%` minimum span clamped inside `0%..100%`) instead of a hardcoded `0%..100%` scale. If `< 2` points exist, render an English notice explaining how to enable `/card-snapshot daily` or `/card-snapshot save`.
- **Rationale**: Provides genuine analytical value (pick-vs-performance quadrant + historical trend) using only existing `UsedCharacters` and `CardSnapshots` data.

### 5. SkiaSharp Memory Lifetime, Icon Caching, Crispness & Source Selection
- **Decision**:
  - Select high-resolution HoYoLAB URLs in `CardSlashCommand.BuildRenderData`: for character cards (`CardTypeCharacter`), prefer the emoji-style character head avatar (`Role.Basic.IconSmall` from cached `HoyolabCardRoleService.GetCardRolesAsync()`, normalized via `HoyolabSharedUtils.NormalizeIconUrl`) with fallback to `LargeIcon` -> `Icon` -> `Image`; for action cards (`!= CardTypeCharacter`), prefer `Image` -> `LargeIcon` -> `Icon` so action cards receive full portrait card art rather than square/low-res thumbnails.
  - Deduplicate remote icon URLs per render, fetch concurrently via `ImageCacheService.LoadHttpImageAsync`, and catch per-URL network/decode failures so missing icons degrade to a clean neutral placeholder shape without aborting the render.
  - Crop source bitmaps via `ComputeCoverSourceRect`, pre-resize cropped bitmaps using `SKBitmap.Resize(new SKSizeI(w, h), Utils.DefaultSamplingOptions)` (disposing intermediate bitmaps immediately via `using`), and draw onto integer-snapped `SKRect` coordinates so icons and rectangular action card frames avoid half-pixel blur and multi-tap downscale softness.
  - Configure `SKFont` instances with `Subpixel = true`, `Edging = SKFontEdging.SubpixelAntialias`, and `Hinting = SKFontHinting.Full` for sharper text rendering on dark backgrounds.
  - Never return a stream wrapping an undisposed `SKData` with dangling native buffers; encode via `using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100); var ms = new MemoryStream(); encoded.SaveTo(ms); ms.Position = 0; return ms;`.
  - Use modern SkiaSharp 4 `SKFont` + `SKTextAlign` + `SKPathBuilder` APIs and dispose all loaded icon `SKBitmap`s, `SKTypeface`s, `SKFont`s, `SKPaint`s, `SKPath`s, `SKShader`s, `SKCanvas`, and `SKBitmap` in `using` / `try-finally` blocks.

### 6. Snapshot Range Query (`CardSnapshotService`)
- **Decision**: Add `GetSnapshotsInRangeAsync(Guid hoyolabAccountId, DateTimeOffset? startCreatedAt, DateTimeOffset? endCreatedAt, CancellationToken)` in `CardSnapshotService` using `AsNoTracking()`, filtering `x.HoyolabAccountId == hoyolabAccountId` plus inclusive date bounds, ordered by `CreatedAt` ascending, projecting only `(Name, SnapshotType, CreatedAt, TotalGames, TotalWins)` (excluding large `CardData` JSON blobs from SQL transfer).
- **Rationale**: Avoids deserializing full `Dictionary<int, CardStatSummary>` JSON payloads for every intermediate snapshot when the trend chart only needs aggregate `TotalGames` and `TotalWins`.

## Risks / Trade-offs

- **Overlapping character avatars on Meta Matrix scatter plot** → Render `38x38` avatars with crisp circular border rings and apply a tight local micro-offset (`minSeparation = 28px`) clustered near the true coordinate without drawing tether lines or stray anchor dots, keeping clusters readable without visual noise.
- **Large `top_win_rate_count` or `top_use_count` parameters creating oversized images or dozens of HTTP fetches** → Clamp image mode counts (`1..15` for win-rate panels, `1..20` for usage panels) and deduplicate icon fetches across panels.
- **HoYoLAB icon CDN failure or empty icon string on older/special cards** → Per-card fault-tolerant loader returns `null` and draws a themed placeholder badge with initials/border.
- **Single-snapshot or All-time users without daily snapshots in `img-charts`** → Render an informative English empty-state inside the Trend panel while still displaying the KPI strip and Meta Matrix scatter plot.
