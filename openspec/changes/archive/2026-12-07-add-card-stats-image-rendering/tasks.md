# Tasks

## 1. Shared Contracts & Skia Card Statistics Renderers

- [x] 1.1 Create card statistics rendering contracts (`ICardStatsImageCreator`, `CardStatsRenderData`, `CardStatRenderItem`, `SnapshotTrendPoint`) in `src/GitcgSharp.Shared/ImageCreators/CardStats/Abstractions/` and verify `GitcgSharp.Shared` compiles cleanly (`dotnet build src/GitcgSharp.Shared/GitcgSharp.Shared.csproj`).
- [x] 1.2 Implement shared Skia drawing helpers (deduplicated concurrent icon loading with fallback placeholders via `ImageCacheService`, `SKFont` text measurement/ellipsis truncation, culture-invariant `0.00%` formatting, and deterministic disposal of all SkiaSharp native resources) in `src/GitcgSkia/ImageCreators/CardStats/`. Verify by compiling `src/GitcgSkia/GitcgSkia.csproj`.
- [x] 1.3 Implement `DashboardCardStatsImageCreator` in `src/GitcgSkia/ImageCreators/CardStats/Dashboard/` (header KPIs, overall win-rate donut gauge, 4 ranked horizontal bar-chart panels with card icons and overall win-rate reference line, and threshold footer) and register it in `ServiceCollectionExtensions.AddGitcgSkia()`. Verify with xUnit tests in `tests/GitcgSkia.Tests/` covering non-empty PNG decoding, empty win-rate filter notices, missing/failing icon URLs, and culture-invariant percentage formatting.
- [x] 1.4 Implement `ChartsCardStatsImageCreator` in `src/GitcgSkia/ImageCreators/CardStats/Charts/` (KPI header, Meta Matrix scatter quadrant plot of `UsedCharacters` with collision-offset character avatars, and `SnapshotTrendPoint` time-series line/area trend chart with `< 2` points fallback notice) and register it in `ServiceCollectionExtensions.AddGitcgSkia()`. Verify with xUnit tests in `tests/GitcgSkia.Tests/` covering `>= 2` snapshot points, `< 2` snapshot points fallback, overlapping scatter points, and missing icon resilience.
- [x] 1.5 Run `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj` via `run-tests` (`dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`) and verify all tests pass with zero warnings/errors.

## 2. Snapshot Range Query, Format Enum & `/card` Command Integration

- [x] 2.1 Add `CardStatsOutputFormat` enum (`img-dashboard` default, `img-charts`, `embed`) in `src/GitcgNetCord.MainApp/Enums/CardStatsOutputFormat.cs` and `CardStatsImageCreatorCollection` in `src/GitcgNetCord.MainApp/Models/CardStatsImageCreatorCollection.cs` (registered in `Extensions.AddAppServices()`), and verify `MainApp` compiles cleanly.
- [x] 2.2 Add `GetSnapshotsInRangeAsync` (using `AsNoTracking()`, ascending `CreatedAt`, projecting summary fields without `CardData` JSON) to `src/GitcgNetCord.MainApp/Entities/Repositories/CardSnapshotService.cs` and verify range filtering and ordering with EF Core InMemory/unit tests in `tests/GitcgNetCord.MainApp.Tests/`.
- [x] 2.3 Update `CardSlashCommand.ExecuteAsync` in `src/GitcgNetCord.MainApp/Commands/Slash/CardSlashCommand.cs` to accept `CardStatsOutputFormat format = CardStatsOutputFormat.ImageDashboard`, clamp image ranking counts (`topWinRateCount` to `1..15`, `topUseCount` to `1..20`), map `PeriodicStatsResult` + `data.CardList` icon URLs + snapshot series into `CardStatsRenderData`, skip `GetApplicationEmojisAsync` for image modes, send PNG attachments via Components V2 (`MediaGalleryProperties` + `attachment://card-stats.png`), and preserve `embed` output and embed error/empty notices. Add unit tests in `tests/GitcgNetCord.MainApp.Tests/CardSlashCommandTests.cs` verifying parameter clamping, render-data mapping, snapshot trend assembly (including live `Present` point), and culture-invariant formatting.
- [x] 2.4 Update `docs/wiki/Card-Stats-and-Reports.md` and `docs/wiki/Card-Stats-and-Reports-vi.md` to document the new `format` parameter (`img-dashboard` default, `img-charts`, `embed`) and rendering count limits for `/card`, verifying syntax tables and descriptions match `CardSlashCommand.ExecuteAsync`.
- [x] 2.5 Run `tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` via `run-tests` (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`) and verify all tests pass.

## 3. End-to-End Solution Verification

- [x] 3.1 Verify Aspire AppHost status (`aspire ps`; stop `main` via `aspire resource main stop` if running), run `dotnet restore GitcgNetCord.slnx`, `dotnet build GitcgNetCord.slnx --configuration Release --no-restore`, and `dotnet test GitcgNetCord.slnx --configuration Release --no-build` with zero errors or test failures, and restart `main` (`aspire resource main start`) if stopped.

## 4. Icon Crispness & Rectangular Action Card Art Revision

- [x] 4.1 Update `CardSlashCommand.BuildRenderData` in `src/GitcgNetCord.MainApp/Commands/Slash/CardSlashCommand.cs` to select higher-resolution HoYoLAB image URLs per card type (`LargeIcon -> Icon -> Image` for characters; `Image -> LargeIcon -> Icon` for action cards), and update `tests/GitcgNetCord.MainApp.Tests/CardSlashCommandTests.cs` to verify character vs action image source selection.
- [x] 4.2 Update `CardStatsSkiaHelpers`, `DashboardCardStatsImageCreator`, and `ChartsCardStatsImageCreator` in `src/GitcgSkia/ImageCreators/CardStats/` to render at higher canvas/icon resolution (`1400px` canvas width, `42x42` circular character icons on Dashboard, `30x51` portrait rectangular frames for action cards preserving `~7:12` card ratio, `36x36` scatter avatars on Charts), use aspect-preserving center-crop (`cover`) drawing with `SKCubicResampler.Mitchell` sampling, and update `tests/GitcgSkia.Tests/` assertions for the updated canvas dimensions and rectangular action card rendering.
- [x] 4.3 Run `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`, `tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`, and full solution Release verification (`dotnet restore GitcgNetCord.slnx`, `dotnet build GitcgNetCord.slnx --configuration Release --no-restore`, `dotnet test GitcgNetCord.slnx --configuration Release --no-build`, stopping/restarting Aspire `main` resource if running) with zero warnings or errors.

## 5. Emoji-Style Character Avatars & Mipmap Downscaling

- [x] 5.1 Resolve character head avatars (`Role.Basic.IconSmall` via cached `HoyolabCardRoleService.GetCardRolesAsync()`, normalized via `HoyolabSharedUtils.NormalizeIconUrl`) in `CardSlashCommand` with fallback to `LargeIcon -> Icon -> Image`, switch `CardStatsSkiaHelpers.CrispSamplingOptions` to mipmapped linear downscaling (`Utils.DefaultSamplingOptions`), and update `CardSlashCommandTests` to verify avatar precedence and fallback.
- [x] 5.2 Run `GitcgSkia.Tests`, `GitcgNetCord.MainApp.Tests` (updating `Debug` outputs for Aspire `main`), run `Release` build & tests (`dotnet build GitcgNetCord.slnx --configuration Release --no-restore; dotnet test GitcgNetCord.slnx --configuration Release --no-build`), and restart `aspire resource main start`.

## 6. High-Legibility Sizing, Pre-Resize & Pixel-Snapped Rendering

- [x] 6.1 Update `CardStatsSkiaHelpers`, `DashboardCardStatsImageCreator`, and `ChartsCardStatsImageCreator` in `src/GitcgSkia/ImageCreators/CardStats/` to use the `1200px`-wide high-legibility layout (`52x52` circular character avatars on `66px` rows, `38x64` portrait rectangular action card frames on `74px` rows, `44x44` scatter avatars on `1200x980` Charts, larger `15.5–18px` typography with `Subpixel = true` / `SKFontEdging.SubpixelAntialias`), pre-resize cropped icons via `SKBitmap.Resize(..., Utils.DefaultSamplingOptions)` onto integer-snapped coordinates, and update `tests/GitcgSkia.Tests/` assertions.
- [x] 6.2 Run `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`, `tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` (syncing `Debug` binaries for Aspire `main`), run full `Release` solution verification, and restart `aspire resource main start`.

## 7. Win-Rate Trend Interval Calculation & Dynamic Y-Axis Scaling

- [x] 7.1 Update `CardSlashCommand.BuildSnapshotTrendPoints` in `src/GitcgNetCord.MainApp/Commands/Slash/CardSlashCommand.cs` to compute per-interval win rates across consecutive snapshots with `deltaGames > 0` when `>= 2` interval steps exist (falling back to cumulative period deltas otherwise), and update `tests/GitcgNetCord.MainApp.Tests/CardSlashCommandTests.cs` to verify interval vs cumulative trend generation.
- [x] 7.2 Update `ChartsCardStatsImageCreator.DrawTrendPanel` in `src/GitcgSkia/ImageCreators/CardStats/Charts/ChartsCardStatsImageCreator.cs` to auto-scale the Y-axis around the observed win-rate range (`±5%` padding, `10%` minimum span clamped within `0%..100%`) with formatted gridlines and mode subtitle, and add tests in `tests/GitcgSkia.Tests/ChartsCardStatsRenderingTests.cs` covering narrow win-rate ranges and axis range computation.
- [x] 7.3 Run `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`, `tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` (syncing `Debug` binaries for Aspire `main`), run full `Release` solution verification, and restart `aspire resource main start`.

## 8. Meta Matrix Clarity & Cleanup

- [x] 8.1 Update `ChartsCardStatsImageCreator.DrawMetaMatrixPanel` in `src/GitcgSkia/ImageCreators/CardStats/Charts/ChartsCardStatsImageCreator.cs` to remove collision tether line segments and anchor dots, render `38x38` circular character avatars with crisp border rings and tight local clustering (`minSeparation = 28f`), add concise labels (`Avg Use` and `Overall`) for the dashed quadrant reference lines, and verify behavior in `tests/GitcgSkia.Tests/ChartsCardStatsRenderingTests.cs`.
- [x] 8.2 Run `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`, `tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` (syncing `Debug` binaries for Aspire `main`), run full `Release` solution verification, and restart `aspire resource main start`.

## Workflow follow-up

- Validate and archive `add-card-stats-image-rendering` via `/openspec-archive-change` once implementation and verification are complete.
