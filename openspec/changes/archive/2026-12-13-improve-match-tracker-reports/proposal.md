# Proposal

## Why

The TCG Match Tracker (`/tcg-track`) reporting experience currently feels cluttered and bare: `/tcg-track stats` sends four stacked embeds at once without visual charts or interactive navigation, while real-time match notifications (`MatchNotificationDeliveryService`) render plain embeds with empty-value fields, no session context (current streak or today's W-L), and an `Exclude from Stats` button even on random matchmaking modes. Addressing GitHub issue [#61](https://github.com/pk9r/gitcg-netcord/issues/61) modernizes both outputs with `GitcgSkia` visuals, interactive controls, contextual form metrics, and teammate-only exclusion rules.

## What Changes

- **Interactive `/tcg-track stats` report:** Replace the four stacked embeds with a single public interactive message featuring tab buttons (`Overview`, `Lineups`, `Characters`, `Matchups`) and quick timeframe buttons (`7d`, `30d`, `All`) restricted to the command invoker.
- **Skia overview dashboard for `/tcg-track stats`:** Render a `GitcgSkia` overview image on the `Overview` tab (KPIs, streak & recent form timeline/chart, mode breakdown, and top lineups) with graceful fallback to a clean text embed if rendering fails; show character names consistently alongside emojis in lineup rankings.
- **Skia match card + contextual real-time notifications:** Render a `GitcgSkia` match card image (outcome, match mode, player names, character portraits and names for both lineups) paired with a compact Discord embed displaying **Current Streak** and **Today's W-L** (computed using the `04:00 AM` server reset boundary across included matches for that UID), with graceful fallback to an improved text embed.
- **Teammate-only stats exclusion:** Add configurable `ToggleableMatchTypes` (defaulting to `["Teammate Invitation"]`) in `MatchTrackingOptions` so random matchmaking modes (`Matching Mode`, `Arena of Champions`) are always included in statistics and never show the `Exclude from Stats` button; enforce this in both UI delivery and `TrackedMatchService.ToggleStatsInclusionAsync`, refreshing contextual Today's W-L / Streak in-place on toggle.
- **Preview & visual test coverage:** Add offline fixtures and preview/visual test coverage for the new match tracker Skia creators in `GitcgSkia.Preview` and `GitcgSkia.Tests`.

## Capabilities

### New Capabilities
<!-- None; all changes extend existing match-tracking and preview capabilities. -->

### Modified Capabilities
- `tcg-match-tracking`: Upgrade `/tcg-track stats` to an interactive tabbed report with a Skia overview image, upgrade real-time match notifications to a Skia match card + contextual streak/daily W-L embed, and restrict per-match stats exclusion to configurable toggleable modes (`Teammate Invitation` by default).
- `match-tracking-service`: Support Skia match card rendering (with text-embed fallback) and package `GitcgSkia` / `GitcgSharp.Shared` in the standalone `MatchTracker` service and Dockerfile.
- `skia-image-preview`: Include match card and match-tracker overview scenarios in offline preview generation and visual tests.

## Impact

- **Infrastructure:** No new databases, caches, or Aspire AppHost resources required; reuses existing PostgreSQL (`TrackedMatches`), `HybridCache`/Redis (`ImageCacheService`, `HoyolabCardRoleService`), and Aspire project wiring.
- **Projects affected:** `GitcgSharp.Shared` (new render DTOs and interfaces), `GitcgSkia` (new match card & match stats overview image creators), `GitcgNetCord.Core` (`MatchTrackingOptions`, `TrackedMatchService`, `MatchNotificationDeliveryService`), `GitcgNetCord.MainApp` (`TcgTrackSlashCommand`, `TcgTrackToggleComponentInteraction`, new stats tab interaction handler, `HoyolabGcgModule`), `GitcgNetCord.MatchTracker` (`Program.cs`, `.csproj`, `Dockerfile`), `tools/GitcgSkia.Preview`, and test projects (`GitcgNetCord.MainApp.Tests`, `GitcgSkia.Tests`).
