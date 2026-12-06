# Proposal

## Why

Currently, `/tcg` only fetches the player's latest 2 replays on demand from HoYoLAB `gcg/basicInfo`, while `/card` and daily reports rely on cumulative `gcg/cardList` totals that cannot separate PvP matches from PvE (`Duel`), `Heated Battle Mode`, or unwanted friendly matches. Players want automated periodic match tracking that notifies them whenever a new match occurs via HoYoLAB `gcg/matchList` (`recent_matches`), while keeping a clean, match-level statistics record that excludes unsuitable modes by default and lets users skip individual matches.

## What Changes

- Add `GetGcgMatchListAsync` to `HoyolabHttpClientService` targeting `event/game_record/genshin/api/gcg/matchList` (`recent_matches` and `favourite_matches`), which preserves all 3 recent matches including `Heated Battle Mode` (unlike `gcg/basicInfo`, which omits it and caps at 2 replays).
- Introduce opt-in periodic TCG match tracking per linked `HoyolabAccount` via a dedicated background worker and processor (`MatchTrackingWorker` / `MatchTrackingProcessor`) running on a configurable fixed interval (default 5 minutes) with silent baseline seeding on first activation.
- Implement sliding-window diffing + composite match signature detection over `recent_matches` to identify new matches accurately (avoiding `game_id`, which HoYoLAB reuses across modes and matches such as `"10"` for `Arena of Champions`, `Matching Mode`, and `Teammate Invitation`).
- Apply a configurable `MatchType` whitelist (`Matching Mode`, `Arena of Champions`, `Teammate Invitation`) so non-whitelisted matches (e.g., `Duel`, `Heated Battle Mode`) still send a Discord notification marked as excluded from statistics while skipping statistical counting.
- Attach interactive `[Exclude from Stats]` / `[Restore to Stats]` buttons to notifications for whitelisted matches so users can exclude or restore individual matches (e.g., unwanted `Teammate Invitation` games) directly from Discord.
- Add separate match-tracking notification destinations (`MatchTrackingDestination`, defaulting to DM and supporting approved guild threads/channels) independent of daily report subscriptions.
- Add `/tcg-track` slash command group (`enable`, `disable`, `subscribe`, `unsubscribe`, `destinations`, `stats`, `history`) in English, keeping the existing `/tcg` command unchanged.

## Capabilities

### New Capabilities
- `tcg-match-tracking`: Periodic HoYoLAB `gcg/matchList` polling for linked accounts, sliding-window new-match detection, configurable `MatchType` whitelist filtering, DM/thread match notifications with per-match stats exclude/restore buttons, destination management, and `/tcg-track` statistics and history queries.

### Modified Capabilities
<!-- No existing spec requirements change; `/tcg` and `card-periodic-stats` remain independent. -->

## Impact

- **Database (PostgreSQL / EF Core)**: New EF Core migration adding `IsMatchTrackingEnabled` (and tracking cursor/window state) on `HoyolabAccounts`, plus new `TrackedMatches` and `MatchTrackingDestinations` tables in `AppDbContext`. `HoyolabAccountService` will disable match tracking and destinations on account removal/re-link while preserving historical `TrackedMatches`.
- **Caches**: Reuses existing `HybridCache` / Redis (`discord:application_emojis`) for character emoji formatting; no new cache infrastructure required.
- **Aspire AppHost Resources**: No new AppHost resources needed; reuses existing `gitcgnetcorddb` (PostgreSQL) and `redis` resources in `src/AppHost/AppHost.cs`.
- **External API & Services**: Adds `GetGcgMatchListAsync` in `src/HoyolabHttpClient`, `HoyolabGcgMatchListService` (or extended `HoyolabGcgBasicInfoService`), `MatchTrackingOptions`, `MatchTrackingProcessor`, `MatchTrackingWorker`, `MatchNotificationDeliveryService`, and `/tcg-track` NetCord modules/handlers in `src/GitcgNetCord.MainApp`.
- **Phase 2 Note (Out of Scope)**: Discord `GuildPresences`-based adaptive polling (triggering/accelerating polling only when a user is playing Genshin Impact) is explicitly deferred to a future change after reliable fixed-interval tracking is established.
