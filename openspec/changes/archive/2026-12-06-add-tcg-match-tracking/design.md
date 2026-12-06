# Design

## Context

See [proposal.md](proposal.md) for motivation and [spec.md](specs/tcg-match-tracking/spec.md) for behavioral requirements.

Live verification against the local PostgreSQL account (`os_asia`, `x-rpc-language: en-us`) revealed three constraints from HoYoLAB's APIs that shape this design:
1. `gcg/basicInfo` (`replays`) drops `Heated Battle Mode` and caps at 2 replays, whereas `event/game_record/genshin/api/gcg/matchList` (`recent_matches`) returns all 3 recent matches including `Heated Battle Mode` and `Duel`.
2. `game_id` is **not** a unique match identifier—it identifies a ruleset/mode (`"10"` is shared across `Arena of Champions`, `Matching Mode`, and `Teammate Invitation`; `"40005"` is `Duel`; `"25"`/`"26"` are `Heated Battle Mode`).
3. `match_time` is reported in game-server local time with minute precision (`second: 0`), and `gcg/matchList` updates within ~1 minute of match completion.

The codebase already has:
- `HoyolabHttpClientService` using `UseCookies = false` with per-account `HoyolabAuthorize` (`ltuid_v2`, `ltoken_v2`).
- `DailySnapshotWorker` / `DailySnapshotProcessor` / `DailyReportDeliveryService` patterns for throttled background account polling, server UTC offset conversion (`DailySnapshotProcessor.GetServerUtcOffset`), `HybridCache` emoji resolution (`discord:application_emojis`), and Discord DM/Thread delivery with automatic disabling on `403`/`404`.
- `AppDbContext` using PostgreSQL (`Npgsql`) in production and EF Core InMemory in unit tests (`CardData` uses explicit `HasConversion` + `ValueComparer` so `jsonb` columns work in both).

## Goals / Non-Goals

**Goals:**
- Separate architectural layers cleanly: `HoyolabHttpClient` DTOs/endpoint, EF Core domain entities & repositories, pure match-window/whitelist/stats services, background polling worker/processor, and NetCord slash-command/button-interaction modules.
- Detect new matches reliably without relying on `game_id`, including consecutive matches occurring in the same minute.
- Keep `MatchTrackingProcessor` decoupled from `MatchTrackingWorker` scheduling so Phase 2 Discord Presence-based adaptive polling can adjust trigger cadence later without rewriting ingestion logic.
- Reuse existing Aspire AppHost resources (`gitcgnetcorddb` PostgreSQL and `redis` for `HybridCache`) with zero new infrastructure dependencies.

**Non-Goals:**
- Discord `GuildPresences` / activity-triggered polling (explicitly deferred to Phase 2).
- Modifying `CardSnapshot`, `/card`, or `DailySnapshotProcessor` statistics (match-level tracking is independent of cumulative `gcg/cardList` data).
- Breaking or altering the existing `/tcg` slash command signature.

## Decisions

### 1. Poll `gcg/matchList` (`recent_matches`) with a New `HoyolabHttpClientService` Method
- **Choice**: Add `GetGcgMatchListAsync(string server, string roleId, HoyolabAuthorize? authorize = null)` to `HoyolabHttpClientService` and `Responses/GcgMatchList/Data.cs` (`recent_matches`, `favourite_matches` reusing existing `Replay` record) wrapped by `HoyolabGcgMatchListService`.
- **Rationale**: `gcg/matchList` preserves all 3 recent matches including `Heated Battle Mode`, matching the requirement to notify on excluded modes while skipping their stats. Keeping `/tcg` on `GetGcgBasicInfoAsync` avoids unintended changes to existing commands.
- **Alternative Considered**: Polling `gcg/basicInfo` (`replays`). Rejected because live API testing showed it omits `Heated Battle Mode` and caps at 2 items.

### 2. Sliding-Window Diff + Composite Match Signature for New-Match Detection
- **Choice**: Store the ordered list of the previous poll's recent match signatures (ordered oldest → newest, max 3 entries) in `HoyolabAccount.RecentMatchWindowJson` (or a dedicated `MatchTrackingState` column/jsonb) and compare against the newly fetched `recent_matches` (reversed from API newest-first to oldest → newest).
  - Each `Replay` produces a deterministic SHA-256/string signature from: `GameId | MatchType | MatchTime(yyyy-MM-dd HH:mm:ss) | IsWin | Self.Name | Opposite.Name | Self.Linups | Opposite.Linups`.
  - Find the largest `k` (`0 <= k <= min(prev.Count, curr.Count)`) such that the last `k` signatures of `prev` equal the first `k` signatures of `curr`. All items in `curr[k..]` are newly detected matches in chronological order.
- **Rationale**: Handles both reused `game_id` (`"10"`) and consecutive identical matches within the same minute (`second: 0`). On initial opt-in (`/tcg-track enable`), the current `recent_matches` signatures are captured immediately as `prev` (silent baseline) so enabling tracking does not spam historical notifications or inflate stats.
- **Alternative Considered**: Deduplicating by `(HoyolabAccountId, GameId)` or `(HoyolabAccountId, MatchTime, OppositeName)`. Rejected because `game_id` is non-unique across matches and same-minute rematches would collide under timestamp keys.

### 3. Configurable `MatchType` Whitelist via `MatchTrackingOptions`
- **Choice**: Bind `MatchTrackingOptions` (`PollingIntervalMinutes = 5`, `AccountThrottleMs = 1500`, `WhitelistedMatchTypes = ["Matching Mode", "Arena of Champions", "Teammate Invitation"]`) via `AddOptionsWithValidateOnStart<MatchTrackingOptions>()`.
- **Rationale**: Whitelist ensures unknown future PvE/event modes never pollute stats, while configuration binding allows adjusting strings without recompilation if HoYoLAB renames or adds competitive modes.

### 4. Data Model & EF Core / PostgreSQL Compatibility
- **Entities**:
  - `HoyolabAccount`: Add `IsMatchTrackingEnabled` (`bool`, default `false`) and `LastMatchWindowJson` (`string?` / `List<string>` `jsonb` with `ValueComparer`) for the sliding-window baseline.
  - `TrackedMatch`:
    - `Id` (`Guid` PK), `HoyolabAccountId` (`Guid?` FK `SetNull` on delete, matching `CardSnapshot`), `DiscordUserId` (`ulong`).
    - `GameId` (`string`), `MatchType` (`string`), `MatchTimeUtc` (`DateTimeOffset` converted via `DailySnapshotProcessor.GetServerUtcOffset(account.Region)`), `IsWin` (`bool`).
    - `SelfName` (`string`), `OppositeName` (`string`).
    - `SelfLineupCardIds` (`List<int>`), `OppositeLineupCardIds` (`List<int>`) resolved at ingestion from `IconSmall` URLs via `HoyolabCardRoleService` (persisted via `jsonb` + `HasConversion` + `ValueComparer` so EF Core InMemory unit tests behave identically to PostgreSQL).
    - `IsWhitelistedMode` (`bool`) and `IsStatsIncluded` (`bool`). Non-whitelisted matches are persisted with `IsWhitelistedMode = false, IsStatsIncluded = false` (or skipped from stats queries via `IsStatsIncluded == true`) so `/tcg-track history` can optionally show them with their excluded badge while `/tcg-track stats` filters strictly on `Where(x => x.IsStatsIncluded)`.
    - `CreatedAt` (`DateTimeOffset`).
    - Indexes: `(HoyolabAccountId, MatchTimeUtc)`, `(HoyolabAccountId, IsStatsIncluded, MatchTimeUtc)`, `DiscordUserId`.
  - `MatchTrackingDestination`:
    - Separate from `DiscordDailyReportThread` (`Id`, `DestinationId` (`ulong`: DM channel ID or Guild Thread ID), `GuildId` (`ulong`: `0` for DM), `DiscordUserId` (`ulong`), `HoyolabAccountId` (`Guid?` FK `Cascade`), `IsEnabled` (`bool`), `CreatedAt`, `UpdatedAt`).
    - Unique index `(DestinationId, HoyolabAccountId)`.
- **Migration Policy**: All schema changes will be generated via `dotnet ef migrations add` and applied via `dotnet ef database update` (`--project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`). Never invoke `Database.Migrate()` or DDL in `Program.cs` or background workers.
- **Query Optimization**: Stats and history queries use `AsNoTracking()`, indexed `HoyolabAccountId` + `IsStatsIncluded` + `MatchTimeUtc` predicates, and server-side filtering before projecting lineup stats.

### 5. Companion `/tcg-track` Command Group + Interactive Notification Toggle
- **Choice**: Register `/tcg-track` as a new slash command group in `HoyolabGcgModule` (`enable`, `disable`, `subscribe`, `unsubscribe`, `destinations`, `stats`, `history`) alongside `/tcg` and `/tcg-card`.
- **Rationale**: NetCord/Discord prohibits a top-level command from having both a direct handler (`/tcg`) and subcommands. Using `/tcg-track` matches `/card` + `/card-snapshot` and preserves full compatibility for `/tcg`.
- **Interactive Skip/Restore**: Notification messages for `IsWhitelistedMode == true` include a button with custom ID `ttrk-toggle:{matchId}` (`[Exclude from Stats]` when `IsStatsIncluded == true`, `[Restore to Stats]` when `false`). The handler validates `context.User.Id == match.DiscordUserId` before toggling and updates the message embed/button in place.
- **Account Removal Cleanup**: Extend `HoyolabAccountService.RemoveHoyolabAccountAsync` (and re-link reset in `AddHoyolabAccountAsync`) to set `IsMatchTrackingEnabled = false`, clear `LastMatchWindowJson`, and disable `MatchTrackingDestinations`, while keeping `TrackedMatches` intact.

### 6. Background Execution & Delivery Reuse
- **Choice**: `MatchTrackingWorker` (`BackgroundService`) creates a DI scope every `PollingIntervalMinutes` (default 5 min) and calls `MatchTrackingProcessor.ProcessPendingAccountsAsync`. `MatchNotificationDeliveryService` delivers embeds to active `MatchTrackingDestinations` using `GatewayClient.Rest.SendMessageAsync` and reuses `HybridCache` (`discord:application_emojis`) for character emojis, automatically disabling destinations on HTTP `403` / `404`.
- **Aspire & ServiceDefaults**: No changes needed to `src/AppHost/AppHost.cs` or `src/ServiceDefaults`; `MainApp` already consumes `gitcgnetcorddb` and `redis`.

## Risks / Trade-offs

- **[Risk] Playing > 3 matches inside a single polling interval (e.g., 4 fast concedes in < 5 minutes)** → **Mitigation**: `recent_matches` only holds 3 entries, so the 4th oldest match would fall off the window. Defaulting to a 5-minute interval (configurable down to 2–3 minutes via `MatchTrackingOptions`) minimizes this risk while keeping HoYoLAB request volume low.
- **[Risk] HoYoLAB adds or renames a PvP `match_type` string** → **Mitigation**: `WhitelistedMatchTypes` is configuration-driven in `appsettings` and unrecognized modes default safely to `IsStatsIncluded = false` while still notifying the user (making missing modes immediately visible).
- **[Risk] New Genshin character released before `HoyolabCardRoleService` cache refreshes** → **Mitigation**: Resolve `IconSmall` URLs defensively; fall back to `:question:` emoji and skip/zero-placeholder unknown IDs without failing match ingestion or notification delivery.
- **[Risk] Expired HoYoLAB token or `IsHideReplays == true`** → **Mitigation**: Catch per-account exceptions in `MatchTrackingProcessor`, log a warning with account UID, preserve the last valid window, and continue processing remaining accounts.

## Migration Plan

1. Stop `main` resource if Aspire is active (`aspire resource main stop`), add EF Core migration (`dotnet ef migrations add AddTcgMatchTracking --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`), and apply (`dotnet ef database update`).
2. Add default `MatchTracking` configuration section in `appsettings.json` (with 5-minute polling interval and default whitelist).
3. Deploy updated `GitcgNetCord.MainApp`; existing accounts default to `IsMatchTrackingEnabled = false` (zero impact until users opt in via `/tcg-track enable`).
4. Rollback: Disable `MatchTrackingWorker` via configuration or revert migration (`dotnet ef database update <PreviousMigration>`).
