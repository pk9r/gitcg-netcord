# Tasks

## 1. Shared Rendering Contracts & Skia Image Creators

- [x] 1.1 Define `MatchCardRenderData`, `IMatchCardImageCreator`, `MatchStatsOverviewRenderData`, and `IMatchStatsOverviewImageCreator` in `src/GitcgSharp.Shared/ImageCreators/MatchTracking/Abstractions/` and verify `GitcgSharp.Shared` builds cleanly
- [x] 1.2 Implement `MatchCardImageCreator` and `MatchStatsOverviewImageCreator` in `src/GitcgSkia/ImageCreators/MatchTracking/` (reusing `CardStatsPalette`, `SkAssetsUtils`, and deterministic `using` disposal for all SkiaSharp native objects), register them in `AddGitcgSkia()`, and verify `GitcgSkia` compiles with zero warnings
- [x] 1.3 Add offline fixtures, preview scenarios (`match-card`, `match-stats`), and unit/visual rendering tests in `tools/GitcgSkia.Preview` and `tests/GitcgSkia.Tests`, and verify `dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj` passes

## 2. Core Match Tracking Rules, Context & Delivery

- [x] 2.1 Add `ToggleableMatchTypes` (default `["Teammate Invitation"]`) to `MatchTrackingOptions` and `IsToggleable(string? matchType)` to `MatchTypeWhitelistFilter`; add unit tests in `tests/GitcgNetCord.MainApp.Tests/MatchWindowAndWhitelistTests.cs` verifying random matchmaking modes are not toggleable while `Teammate Invitation` is
- [x] 2.2 Add `GetNotificationContextAsync` (Current Streak & Today's W-L at `04:00 AM` server reset across `IsStatsIncluded == true` matches) and enforce toggleable-mode validation in `TrackedMatchService.ToggleStatsInclusionAsync`; verify unit tests in `tests/GitcgNetCord.MainApp.Tests/TrackedMatchAndDestinationTests.cs` pass
- [x] 2.3 Wire `GitcgSharp.Shared` into `GitcgNetCord.Core`, update `MatchNotificationDeliveryService` and `MatchTrackingProcessor` to render the Skia match-card attachment (falling back to a fixed structured text embed without empty-value fields), include Current Streak and Today's W-L, and attach `ttrk-toggle` only for toggleable modes; verify `tests/GitcgNetCord.MainApp.Tests/MatchTrackingProcessorAndDeliveryTests.cs` passes
- [x] 2.4 Wire `GitcgSkia` (`AddHttpClient()` + `AddGitcgSkia()`) into `src/GitcgNetCord.MatchTracker/Program.cs` and `GitcgNetCord.MatchTracker.csproj`, update `src/GitcgNetCord.MatchTracker/Dockerfile`, and verify `tests/GitcgNetCord.MainApp.Tests/MatchTrackerServiceTests.cs` passes

## 3. MainApp `/tcg-track stats` Interactive UI & Toggle Handler

- [x] 3.1 Update `TcgTrackToggleComponentInteraction` to reject non-toggleable matches cleanly and refresh the embed's Current Streak, Today's W-L, stats status, and button in-place when toggling a `Teammate Invitation` match; verify unit tests cover authorized, unauthorized, and non-toggleable cases
- [x] 3.2 Refactor `/tcg-track stats` in `TcgTrackSlashCommand` and add `TcgTrackStatsComponentInteraction` (wired in `HoyolabGcgModule`) to serve a single public message with invoker-restricted `Overview` | `Lineups` | `Characters` | `Matchups` tabs and `7d` | `30d` | `All` timeframe buttons, Skia overview PNG on `Overview` (with text fallback), and character names alongside emojis in lineup rankings; verify unit tests cover embed/component building and invoker checks
- [x] 3.3 Update `docs/wiki/TCG-Match-Tracking.md` and `docs/wiki/TCG-Match-Tracking-vi.md` to document the new interactive `/tcg-track stats` report, Skia match cards, Today's W-L/Streak context, and teammate-only exclusion button

## 4. Solution-Wide Verification

- [x] 4.1 Run `dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj` and `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` and confirm all tests pass
- [x] 4.2 Run `dotnet build GitcgNetCord.slnx --configuration Release` and `dotnet test GitcgNetCord.slnx --configuration Release --no-build` and generate offline preview PNGs via `tools/GitcgSkia.Preview` to visually confirm `match-card` and `match-stats` output
