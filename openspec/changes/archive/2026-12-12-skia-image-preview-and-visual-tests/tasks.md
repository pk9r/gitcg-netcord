# Tasks

## 1. Project Scaffolding and Shared Offline Fixtures

- [x] 1.1 Create `tools/GitcgSkia.Preview/GitcgSkia.Preview.csproj` referencing `GitcgSkia`, `GitcgSharp.Shared`, and `HoyolabHttpClient`, register it in `GitcgNetCord.slnx` under `/tools/`, add a `ProjectReference` from `tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`, and verify `dotnet build GitcgNetCord.slnx` succeeds.
- [x] 1.2 Implement `SyntheticIconHttpMessageHandler` and deterministic offline fixture builders (`DeckRenderFixtures` and `CardStatsRenderFixtures`) covering all 5 creators plus edge cases (Arcane Legend, dual-skill costs, long names, broken/corrupt/empty icon URLs, empty win-rate lists, `< 2` snapshot points, overlapping scatter points), and verify deterministic output and proper Skia object disposal via unit tests.

## 2. Standalone Preview CLI and Documentation

- [x] 2.1 Implement the offline preview runner and self-contained HTML gallery generator (`index.html`) in `tools/GitcgSkia.Preview` supporting `--creator`, `--out`, and `--open` flags, and verify `dotnet run --project tools/GitcgSkia.Preview -- --out <dir>` writes all PNGs and `index.html` cleanly with exit code 0.
- [x] 2.2 Implement `--live <sharing-code>` and `--cache-dir` support in `tools/GitcgSkia.Preview` using `HoyolabHttpClientService.DecodeCardCodeAsync` and `DiskCachingHttpMessageHandler` with English error messages and non-zero exit codes on invalid codes or HTTP failures, and verify error handling via unit tests on CLI option parsing / failure paths.
- [x] 2.3 Document how to run the local image preview CLI, live deck-code mode, and golden baseline updates in `docs/skia-image-testing.md` (outside `docs/wiki/`), and verify the documented offline preview command runs as written.

## 3. Tolerant Golden-Image Visual Regression Tests

- [x] 3.1 Implement `VisualRegressionAssert` in `tests/GitcgSkia.Tests` using SkiaSharp pixel-diff comparison (strict dimension check, configurable per-channel and changed-pixel tolerances), `TestResults/visual-diffs/` diagnostic `actual.png` + `diff.png` output on mismatch, and `UPDATE_GOLDEN_IMAGES=1` baseline regeneration support, and verify mismatch/tolerance behavior with dedicated unit tests.
- [x] 3.2 Generate checked-in golden baseline PNGs under `tests/GitcgSkia.Tests/GoldenImages/` and add visual regression tests covering all 5 creators (`SimplestDeckImageCreator`, `GameBackgroundDeckImageCreator`, `GenshincardsDeckImageCreator`, `DashboardCardStatsImageCreator`, `ChartsCardStatsImageCreator`) and edge-case scenarios, verifying `dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj` passes with 0 failures.

## 4. Solution-Wide Verification

- [x] 4.1 Run `dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj` and `dotnet build GitcgNetCord.slnx --configuration Release` (plus `dotnet run --project tools/GitcgSkia.Preview`) to verify all builds, tests, and preview outputs pass cleanly with no lingering temporary artifacts.

## Workflow follow-up

- Sync the `skia-image-preview` spec and archive the `skia-image-preview-and-visual-tests` change after implementation and verification complete.
