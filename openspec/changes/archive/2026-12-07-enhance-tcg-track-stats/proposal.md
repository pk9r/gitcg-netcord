# Proposal

## Why

`/tcg-track stats` currently surfaces only basic win/loss totals and a single top-characters list, leaving rich match-level data already stored in `TrackedMatch`—such as full 3-character lineups, opponent lineups, opponent names, match timestamps, and per-mode breakdowns—unused. Expanding `/tcg-track stats` into a multi-embed analytical summary gives players actionable deck, matchup, and form insights that HoYoLAB's aggregate `/card` endpoint cannot provide.

## What Changes

- Expand `/tcg-track stats` aggregation in `TrackedMatchService` to compute:
  - **Form & Streaks**: current win/loss streak, best win streak, recent form (last 10 matches), and per-mode breakdown when no `matchType` filter is applied.
  - **Lineup (Deck) Statistics**: canonicalized (order-independent) 3-character `SelfLineupCardIds` usage, wins/losses, win rates, and thresholded best/lowest win-rate lineups.
  - **Expanded Character Statistics**: separate most-used, best win-rate, and lowest win-rate character rankings gated by a minimum-games threshold.
  - **Matchup & Opponent Statistics**: most-faced and hardest opponent characters (`OppositeLineupCardIds`), most-faced opponent lineups with player win rates, and head-to-head records against frequent opponents (`OppositeName` with >= 2 matches).
- Upgrade `/tcg-track stats` slash command filters and UX:
  - Add autocomplete support for `matchType` (from configured whitelisted modes and tracked match history).
  - Add optional `character` parameter (with character role autocomplete) to scope all statistics to matches where the player used that character.
  - Add optional `minGames` parameter (default `"3"`, accepting integer counts or percentages such as `"10%"`) to filter small-sample noise from best/lowest win-rate rankings.
  - Replace the single stats embed with a 4-embed Discord response (Overview & Form, Your Lineups, Your Characters, Matchups & Opponents) in English.

## Capabilities

### New Capabilities

<!-- None -->

### Modified Capabilities

- `tcg-match-tracking`: Expand the tracked match statistics query and Discord presentation requirements to support multi-embed analytics (form/streaks, mode breakdown, canonicalized lineups, thresholded best/lowest character & lineup win rates, opponent matchups, and frequent head-to-head opponents) plus `character`, `minGames`, and `matchType` autocomplete filtering.

## Impact

- **Application Code**: `src/GitcgNetCord.MainApp` (`TrackedMatchService`, `TcgTrackSlashCommand`, new autocomplete providers under `Commands/Autocompletes/`).
- **Tests**: `tests/GitcgNetCord.MainApp.Tests` (`TrackedMatchAndDestinationTests`, `TcgTrackCommandsTests`).
- **Documentation**: `docs/wiki/TCG-Match-Tracking.md` (optional follow-up doc update for new `/tcg-track stats` options).
- **Infrastructure Requirements**: No new databases, EF Core migrations, caches, external APIs, or Aspire AppHost resources are required; all computations use the existing `TrackedMatches` table, `HoyolabCardRoleService` cache, and Discord application emoji cache.
