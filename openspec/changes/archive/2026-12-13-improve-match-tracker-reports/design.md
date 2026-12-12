# Design

## Context

See `proposal.md` for motivation and scope. Currently:
- `GitcgSharp.Shared` defines render abstractions (`ICardStatsImageCreator`, `CardStatsRenderData`, `IDeckImageCreator`) without SkiaSharp native dependencies.
- `GitcgSkia` implements image rendering using `ImageCacheService`, `SkAssetsUtils`, and `CardStatsPalette`/`CardStatsSkiaHelpers` and is wired into `GitcgNetCord.MainApp` via `AddGitcgSkia()`.
- `GitcgNetCord.Core` hosts `MatchTrackingOptions`, `TrackedMatchService`, `MatchNotificationDeliveryService`, and `MatchTrackingProcessor`, which runs in the standalone `GitcgNetCord.MatchTracker` worker (as well as being invoked by `MainApp` for `/tcg-track` commands and component interactions).
- `GitcgNetCord.Core` and `GitcgNetCord.MatchTracker` do not yet reference `GitcgSharp.Shared` or `GitcgSkia`.

## Goals / Non-Goals

**Goals:**
- Separate render contracts (`GitcgSharp.Shared`), Skia rendering (`GitcgSkia`), domain/delivery (`GitcgNetCord.Core`), and NetCord UI handlers (`GitcgNetCord.MainApp`).
- Render a deterministic `GitcgSkia` match card for real-time notifications and a `GitcgSkia` overview dashboard for `/tcg-track stats` with crisp typography and deterministic disposal of all `SKBitmap`, `SKCanvas`, `SKImage`, `SKFont`, and `SKPaint` resources.
- Support graceful fallback to clean English text embeds whenever Skia rendering or card icon loading fails, and ensure `IMatchNotificationSender` / `MatchNotificationDeliveryService` remain easy to unit-test with optional dependencies.
- Enforce teammate-only stats exclusion cleanly in both configuration/UI and backend `TrackedMatchService.ToggleStatsInclusionAsync`.
- Keep `/tcg-track stats` interactive navigation responsive and invoker-scoped without requiring database schema changes.

**Non-Goals:**
- No EF Core schema changes or new PostgreSQL tables/migrations (`TrackedMatches` already persists `GameUid`, `Region`, `MatchType`, `MatchTimeUtc`, `IsWin`, `SelfName`, `OppositeName`, `SelfLineupCardIds`, `OppositeLineupCardIds`, `IsWhitelistedMode`, `IsStatsIncluded`).
- No new Aspire AppHost infrastructure resources (`MainApp` and `MatchTracker` already share PostgreSQL and Redis via `src/AppHost/AppHost.cs`).
- No changes to `/tcg-track history` output format beyond preserving existing behavior.

## Decisions

### 1. Cross-Project Rendering Abstractions (`GitcgSharp.Shared` -> `GitcgSkia` -> `Core` / `MainApp` / `MatchTracker`)
- **Decision:** Define `IMatchCardImageCreator` (`MatchCardRenderData`) and `IMatchStatsOverviewImageCreator` (`MatchStatsOverviewRenderData`) in `GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions`. Add a lightweight project reference from `GitcgNetCord.Core` to `GitcgSharp.Shared` (no SkiaSharp native dependency in `Core`), and inject `IMatchCardImageCreator?` optionally into `MatchNotificationDeliveryService` (resolved from DI when registered). Register `AddGitcgSkia()` (plus `AddHttpClient()`) in both `MainApp` and `MatchTracker`, and update `src/GitcgNetCord.MatchTracker/Dockerfile` to copy `src/GitcgSkia` and `src/GitcgSharp.Shared`.
- **Alternative considered:** Moving `MatchNotificationDeliveryService` out of `Core` into `MainApp` and `MatchTracker`. Rejected because `Core` already owns `MatchTrackingProcessor`, `MatchNotificationDeliveryService`, and unit tests. Using `GitcgSharp.Shared` abstractions mirrors how `CardStatsRenderData` and `ICardStatsImageCreator` are decoupled.

### 2. Real-Time Match Card Visuals + Contextual Today's W-L & Streak
- **Decision:**
  - `MatchCardImageCreator` renders a compact horizontal card (`1100px` wide) using `CardStatsPalette` dark surface styling: top status banner (`VICTORY` / `DEFEAT` accent + `MatchType` + server timestamp/UID), two side-by-side team panels (`SelfName` vs `OppositeName`) each displaying 3 character portraits (`IconSmall` / card art via `ImageCacheService`) with character names underneath (falling back to `#CardId` / `Unknown` if unresolved).
  - Contextual metrics (**Current Streak** and **Today's W-L**) are computed by `TrackedMatchService.GetNotificationContextAsync(gameUid, region, cancellationToken)` using `IsStatsIncluded == true` matches for that `GameUid` and the `04:00 AM` server reset boundary (`(matchTimeUtc.ToOffset(offset) - TimeSpan.FromHours(4)).Date == (now.ToOffset(offset) - TimeSpan.FromHours(4)).Date`, matching `DailyReportDeliveryService.GetSnapshotGameDate`).
  - Placing **Current Streak**, **Today's W-L**, and **Statistics status** in the compact embed accompanying the PNG (rather than baking them into the PNG) allows `TcgTrackToggleComponentInteraction` to update streak, today's W-L, stats status, and the button in-place via `ModifyResponseAsync` without re-rendering or re-uploading the image.
  - Because `MatchNotificationDeliveryService` needs character names and icon URLs to build `MatchCardRenderData`, inject `HoyolabCardRoleService?` (optional) or resolve a `IReadOnlyDictionary<int, (string Name, string IconUrl)>` once per polling cycle in `MatchTrackingProcessor` and pass it into `DeliverMatchNotificationAsync` (similar to `emojis`) to avoid repeated metadata calls across matches.
- **Alternative considered:** Embedding Today's W-L directly inside the PNG. Rejected because toggling a `Teammate Invitation` match would either leave stale numbers in the PNG or require re-uploading a fresh attachment on button click.

### 3. Teammate-Only Exclusion Configuration & Enforcement
- **Decision:** Add `ToggleableMatchTypes` (`List<string>`, default `["Teammate Invitation"]`) to `MatchTrackingOptions` and expose `IsToggleable(string? matchType)` on `MatchTypeWhitelistFilter` (true only when both whitelisted and present in `ToggleableMatchTypes`).
  - `MatchNotificationDeliveryService.BuildMatchNotificationMessage` renders the `ttrk-toggle` button only when `isToggleableMode` is true (computed via `MatchTypeWhitelistFilter` or defaulting to `Teammate Invitation` when `whitelistFilter` is omitted in static helpers).
  - `TrackedMatchService.ToggleStatsInclusionAsync` accepts `MatchTypeWhitelistFilter` (or checks toggleable modes) and returns a distinct status (`IsToggleable = false`) when invoked on non-toggleable matches (`Matching Mode`, `Arena of Champions`, or non-whitelisted modes), so `TcgTrackToggleComponentInteraction` rejects stale buttons from older notifications with an ephemeral English error.
- **Alternative considered:** Hardcoding `"Teammate Invitation"` only in the UI builder. Rejected because stale buttons on pre-upgrade `Matching Mode` notifications would still mutate `IsStatsIncluded` in the database, and configuration keeps mode rules consistent with `WhitelistedMatchTypes`.

### 4. `/tcg-track stats` Interactive Tabs, Timeframe Buttons, and Skia Overview
- **Decision:**
  - Consolidate `/tcg-track stats` into a single public message with 2 `ActionRowProperties`:
    - Row 1 (Tabs): `Overview` | `Lineups` | `Characters` | `Matchups` (active tab highlighted via `ButtonStyle.Primary`, others `ButtonStyle.Secondary`).
    - Row 2 (Quick Timeframes): `7d` | `30d` | `All` (active timeframe highlighted; if user supplied a custom `days` value like `14`, none of `7d`/`30d`/`All` are pre-highlighted until clicked).
  - **CustomId & State Strategy:** Encode filter state compactly in `customId` OR store a short-lived interactive session payload in `HybridCache` keyed by a short token (`ttrk-stats:{userId}:{token}:{action}:{value}`) with `customId` length well under Discord's 100-character limit, plus fallback/validation:
    - Actually, because `matchTypeFilter` can be arbitrary text and `customId` is capped at 100 chars, storing a compact `TcgTrackStatsSessionState(DiscordUserId, GameUid, Region, MatchTypeFilter, Days, CharacterCardId, MinGames)` in `HybridCache` (1-day expiration, or fallback stateless query params when `matchTypeFilter` is short? No—`HybridCache` with Redis in production is shared, and `customId` format `ttrk-stats:{invokerUserId}:{sessionId}:{action}` stays ~55 chars). Wait: if cache expires after 24h, returning a clean ephemeral `"This stats view has expired. Please run /tcg-track stats again."` handles stale buttons gracefully—AND we can avoid extra cache misses for default/simple queries if needed, though 24h Redis `HybridCache` is already standard in `MainApp` (e.g., `HoyolabWebAuthSessionStore` / `HybridCache`). Even better: encode `(invokerUserId, uid, days, charId, minGames, tab)` directly in `customId` when `matchType` is empty/mapped, OR use `HybridCache` consistently for all sessions so behavior is uniform and safe against arbitrary mode strings!
  - **Invoker Restriction:** Compare `context.User.Id != invokerUserId`; if different, reply ephemerally (`"Only the user who ran this command can switch tabs or timeframes. Run /tcg-track stats to view your own stats."`) without modifying the message.
  - **Skia Overview Image (`MatchStatsOverviewImageCreator`):** Renders a `1200px`-wide dashboard image using `CardStatsPalette` featuring:
    - Header with UID / Region / Scope and Win-Rate Donut gauge (`DrawHeaderWithDonut`-style)
    - KPI cards (`Games`, `Wins / Losses`, `Current Streak`, `Best / Worst Streak`)
    - Recent Form bar/timeline (up to last 20 or 10 matches W/L blocks + rolling win-rate line)
    - Mode Breakdown bars (when unfiltered by mode) + Top 3 Lineups with character portraits and names
  - When switching away from `Overview` (to `Lineups`, `Characters`, or `Matchups`), remove/omit the Overview attachment (`m.Attachments = []`) and render the structured embed for that tab; when switching back to `Overview` (or changing timeframe on `Overview`), re-render/attach the `MatchStatsOverview` PNG. (Note: verify NetCord `ModifyResponseAsync` clears attachments with `m.Attachments = []` when moving off `Overview`, and attaches fresh stream when moving back to `Overview`!)
  - In `BuildLineupListText`, always include character names alongside emojis for both `Most Played Lineups` and `Best Win Rate` / `Lowest Win Rate` (fitting comfortably in a dedicated tab embed).

### 5. Skia Memory & Native Disposal
- All `SKBitmap`, `SKCanvas`, `SKImage`, `SKFont`, `SKPaint`, `SKPath`, and `MemoryStream` / `SKData` objects are strictly wrapped in `using` blocks. Returned PNG `MemoryStream` is positioned at `0` and disposed by caller (`await using var stream = ...`).

## Risks / Trade-offs

- **[Risk] `HybridCache` expiration on `/tcg-track stats` buttons after 24h** → Mitigation: Return a clear ephemeral English prompt instructing the user to re-run `/tcg-track stats`, and keep a 24-hour TTL in `HybridCache`.
- **[Risk] `MatchTracker` container image size / Alpine SkiaSharp native libs** → Mitigation: `GitcgNetCord.MainApp/Dockerfile` already runs `GitcgSkia` on `mcr.microsoft.com/dotnet/aspnet:11.0-alpine` with identical base image; mirror its `COPY` steps in `GitcgNetCord.MatchTracker/Dockerfile` and verify `dotnet build` / `dotnet test`.
- **[Risk] NetCord `ModifyResponseAsync` behavior when switching between attachment (`Overview`) and embed-only tabs (`Lineups`/`Characters`/`Matchups`)** → Mitigation: Explicitly set `m.Attachments = ...` on `ModifyResponseAsync` and test both transitions; keep text-embed fallback if image creation throws.
- **[Risk] Cross-platform font rendering differences in Skia visual tests** → Mitigation: Use embedded `Roboto` fonts via `SkAssetsUtils` and existing `VisualRegressionAssert` tolerant pixel-diff thresholds in `GitcgSkia.Tests`.
