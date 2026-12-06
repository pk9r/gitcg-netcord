# Design

## Context

See [proposal.md](proposal.md) for motivation. Currently, [`TrackedMatchService.GetStatsAsync`](../../../src/GitcgNetCord.MainApp/Entities/Repositories/TrackedMatchService.cs) loads included `TrackedMatch` rows for an account and computes only overall totals plus a single per-character aggregation, which [`TcgTrackSlashCommand.BuildStatsEmbed`](../../../src/GitcgNetCord.MainApp/Commands/Slash/TcgTrackSlashCommand.cs) renders into one Discord embed.

All required match-level fields (`MatchType`, `MatchTimeUtc`, `IsWin`, `SelfLineupCardIds`, `OppositeLineupCardIds`, `OppositeName`, `IsStatsIncluded`, `CreatedAt`) are already persisted in PostgreSQL (`TrackedMatches`). No SkiaSharp image rendering, new Aspire resources, or EF Core schema migrations are needed.

## Goals / Non-Goals

**Goals:**
- Separate statistical computation (`TrackedMatchService`) from Discord embed formatting (`TcgTrackSlashCommand`) and autocomplete providers (`Commands/Autocompletes`).
- Provide deep per-match analytics: streaks/recent form, per-mode breakdown, canonicalized 3-character lineup stats, thresholded best/lowest win-rate rankings for both lineups and characters, opponent matchup stats, and frequent head-to-head opponents.
- Keep EF Core querying lightweight and stay strictly within Discord embed limits (<= 10 embeds, <= 1024 chars per field value, <= 6000 chars total per message) even with custom `<:id:snowflake>` emoji strings.

**Non-Goals:**
- Persisting new fields from HoYoLAB or adding EF Core migrations.
- Building stateful Discord button pagination for stats (all 4 embeds are returned in a single reply, matching `/card`).
- Altering `/tcg-track history` or `/card` behavior.

## Decisions

### 1. Canonical Lineup Grouping (Order-Independent Sorted Card IDs)
- **Choice**: Group 3-character lineups (`SelfLineupCardIds` and `OppositeLineupCardIds`) by sorting non-zero `CardId` values ascending into a canonical key (requiring 3 valid non-zero card IDs for a complete lineup; incomplete/unresolved lineups containing `0` are omitted from lineup-level rankings while valid non-zero IDs still count toward single-character stats).
- **Rationale**: Players frequently swap starting active character order across matches with the same deck archetype; canonical sorting prevents splitting one deck into up to 6 permutations.
- **Alternative Considered**: Preserving raw list order to distinguish lead character. Rejected for the default view because small per-player sample sizes would fragment quickly.

### 2. Minimum Games Threshold (`minGames`) Parsing
- **Choice**: Add an optional `string minGames = "3"` parameter parsed similarly to `CardStatsCalculator` (`minUseCount`), supporting both positive integer counts (e.g. `"3"`, `"5"`) and percentages of total filtered games (e.g. `"10%"`, computing `Math.Max(1, (int)(totalGames * percent / 100))` or floor/inclusive `>=` threshold — specifically `games >= minGamesValue` with integer default `3` and minimum `1` when percentage > 0, or `0` if `"0"` is explicitly passed).
- **Rationale**: Reuses a pattern players already understand from `/card` while preventing 1W/0L (100%) or 0W/1L (0%) noise from dominating Best/Lowest Win Rate fields.
- **Alternative Considered**: Fixed hardcoded threshold `>= 3` without parameter. Rejected because high-volume players may want `"10"` and new trackers may want `"1"`.

### 3. Single-Query In-Memory Aggregation in `TrackedMatchService`
- **Choice**: Fetch filtered `TrackedMatch` rows once via `AsNoTracking()` (filtering `HoyolabAccountId` and `IsStatsIncluded`, plus `days` cutoff in SQL; applying `matchType` case-insensitive equality and `character` containment cleanly, ordered chronologically by `MatchTimeUtc` then `CreatedAt`), then compute all summary projections (streaks, recent form, mode breakdown, lineups, characters, opponent characters/lineups, frequent opponents) in a single pass in memory.
- **Rationale**: A single user's tracked matches are bounded (typically tens to low thousands of rows) and already indexed on `(HoyolabAccountId, IsStatsIncluded, MatchTimeUtc)`. Computing all 6 projections in one query avoids 6 separate DB round-trips and eliminates N+1 or PostgreSQL JSON/array translation subtleties for `List<int>` canonical sorting.
- **Alternative Considered**: Multiple SQL `GROUP BY` queries via EF Core. Rejected due to PostgreSQL primitive-collection grouping complexity and higher round-trip latency.

### 4. Multi-Embed Layout & Discord Field Length Guardrails
- **Choice**: Replace `BuildStatsEmbed` with `BuildStatsEmbeds(...)` returning `IReadOnlyList<EmbedProperties>` (1 notice embed when `TotalGames == 0`, or 4 embeds when `TotalGames > 0`: `Overview & Form`, `Your Lineups`, `Your Characters`, `Matchups & Opponents`). Truncate/cap each list (e.g. Top 5 lineups/matchups, Top 5-10 characters, Top 5 frequent opponents) and enforce a safe character budget helper (`<= 1024` chars per field value) so custom Discord emojis (`<:name:id>`) never trigger HTTP 400 Bad Request.
- **Rationale**: Mirrors `/card`'s proven multi-embed pattern in `CardSlashCommand` while guaranteeing Discord API compliance. For 3-card lineup rows, render `<emoji1> <emoji2> <emoji3>` paired with short/full card names when space permits or emoji-only fallback if a field approaches 1024 characters.

### 5. Autocomplete Providers for `character` and `matchType`
- **Choice**:
  - Add `CharacterAutocompleteProvider` using `HoyolabCardRoleService.GetCardRolesAsync()` (matching `CardAutocompleteProvider` pattern, returning `Basic.ItemId.ToString()` or `int` card ID with character name, capped at 25).
  - Add `MatchTypeAutocompleteProvider` combining `MatchTrackingOptions.WhitelistedMatchTypes` with distinct `MatchType` values from the user's tracked matches in `AppDbContext`, capped at 25.
- **Rationale**: Improves discoverability of exact HoYoLAB mode strings (`Matching Mode`, `Arena of Champions`, `Teammate Invitation`, `Duel`, etc.) and character filtering without manual typing errors.

## Risks / Trade-offs

- **Discord 1024-char field limit with custom emojis** -> Use compact line formatting (`1. <e1><e2><e3> Name1 / Name2 / Name3 — 12g (66.67%, 8W/4L)`), cap list items (Top 5 for lineups/matchups, Top 5 for Best/Lowest, Top 10 for Most Used Characters), and guard field builders against exceeding 1024 characters.
- **Unresolved character icons stored as `0` in `SelfLineupCardIds` / `OppositeLineupCardIds`** -> Exclude `0` from character stats and skip lineups with fewer than 3 valid (`> 0`) card IDs from 3-card deck rankings so corrupted/unknown lineups don't pollute deck stats.
- **Ties and chronological ordering for streaks** -> Sort matches by `MatchTimeUtc` ascending, then `CreatedAt` ascending when computing `CurrentStreak`, `BestWinStreak`, and `RecentForm` (last 10 matches), ensuring deterministic streak calculation even when multiple matches share the same minute (`second: 0`).
- **Breaking existing unit test callers of `BuildStatsEmbed`** -> Update `TcgTrackCommandsTests` to target the new multi-embed builder (`BuildStatsEmbeds`) or keep a thin test-friendly structure cleanly reviewed via `csharp-refactoring`.
