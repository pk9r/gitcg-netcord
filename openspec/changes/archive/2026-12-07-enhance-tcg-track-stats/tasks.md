# Tasks

## 1. Core Statistics Aggregation (`TrackedMatchService`)

- [x] 1.1 Define expanded summary DTOs (`LineupTrackedStat`, `ModeTrackedStat`, `OpponentTrackedStat`, `MatchFormSummary`, and updated `TrackedMatchStatsSummary`) plus `minGames` threshold parsing (supporting integer counts and percentages, defaulting to `"3"`) in `TrackedMatchService`, and verify threshold edge cases (`"0"`, `"3"`, `"20%"`, invalid inputs) with unit tests in `TrackedMatchAndDestinationTests`.
- [x] 1.2 Extend `TrackedMatchService.GetStatsAsync` to accept optional `characterId` and `minGames` filters, filter strictly on `IsStatsIncluded`, sort chronologically for streaks (`CurrentStreak`, `BestWinStreak`) and `RecentForm` (up to 10 matches), compute per-mode breakdown, canonicalize complete 3-character `SelfLineupCardIds` and `OppositeLineupCardIds` (sorted ascending, excluding incomplete `0` entries), compute thresholded best/lowest win-rate lists for lineups and characters, aggregate opponent characters and frequent opponents (`OppositeName` with >= 2 matches), and verify all projections with unit tests in `TrackedMatchAndDestinationTests`.

## 2. Autocomplete Providers & NetCord Command Handlers

- [x] 2.1 Add `CharacterAutocompleteProvider` (using `HoyolabCardRoleService.GetCardRolesAsync`) and `MatchTypeAutocompleteProvider` (combining `MatchTrackingOptions.WhitelistedMatchTypes` and distinct tracked match types from `AppDbContext`) under `src/GitcgNetCord.MainApp/Commands/Autocompletes/`, and verify compilation and suggestion filtering/25-item cap via unit tests in `TcgTrackCommandsTests`.
- [x] 2.2 Update `TcgTrackSlashCommand.StatsAsync` to add `matchType` autocomplete, optional `character` (with `CharacterAutocompleteProvider`), and optional `minGames` (default `"3"`) parameters with English validation error embeds for invalid `days` or `minGames`, and verify DI/command registration cleanly in `TcgTrackCommandsTests`.
- [x] 2.3 Replace `TcgTrackSlashCommand.BuildStatsEmbed` with `BuildStatsEmbeds` returning 1 empty-scope notice embed or 4 English embeds (`Overview & Form`, `Your Lineups`, `Your Characters`, `Matchups & Opponents`) with deterministic `0.00%` formatting and `<= 1024`-character field truncation/guardrails, and verify multi-embed content, culture invariance, character scope labels, and field-length bounds in `TcgTrackCommandsTests`.
- [x] 2.4 Update `docs/wiki/TCG-Match-Tracking.md` to document the new `/tcg-track stats` parameters (`character`, `minGames`, `matchType` autocomplete) and 4-embed output, and verify all examples match the implemented slash command signature.

## 3. Scoped Verification

- [x] 3.1 Run the scoped test suite (`dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`) using `run-tests` after all edits and verify all tests pass with zero failures.
