# Design

## Context

`TrackedMatches` previously stored `HoyolabAccountId` (a surrogate `Guid` foreign key to `HoyolabAccounts`) and `DiscordUserId`, without persisting `GameUid` or `Region`. Because `HoyolabAccount` rows are scoped per `(DiscordUserId, GameRoleId)`, match history and statistics were coupled to a specific Discord link rather than the player's Genshin Impact UID (see `proposal.md` for motivation).

## Goals / Non-Goals

**Goals:**
- Decouple `TrackedMatch` persistence completely from `HoyolabAccounts` and `DiscordUsers` by keying matches on `GameUid` (`HoyolabAccount.GameRoleId`) and storing `Region` on `TrackedMatch`.
- Backfill existing `TrackedMatches` rows cleanly via EF Core CLI migration (`dotnet ef`) without losing historical matches.
- Deduplicate match persistence when multiple Discord accounts link and poll the same `GameUid`, without breaking detection of consecutive identical matches within the same minute.
- Keep slash command and `/dashboard` account resolution scoped to the caller's linked HoYoLAB accounts while reading `TrackedMatches` by `GameUid`.

**Non-Goals:**
- Opening `/tcg-track stats` or `/tcg-track history` to arbitrary unlinked UIDs.
- Migrating `CardSnapshots` or other `HoyolabAccount`-owned tables in this change.
- Introducing a separate `GameProfile` parent table or foreign key for `GameUid`.

## Decisions

### 1. Store `GameUid` and `Region` directly on `TrackedMatch` (remove `HoyolabAccountId` and `DiscordUserId`)
- **Decision:** Remove `HoyolabAccountId`, `DiscordUserId`, and the `HoyolabAccount` navigation property from `TrackedMatch` (and `ICollection<TrackedMatch>` from `HoyolabAccount`), replacing them with `GameUid` (`varchar(10)`) and `Region` (`varchar(10)`), indexed by `(GameUid, MatchTimeUtc)` and `(GameUid, IsStatsIncluded, MatchTimeUtc)`.
- **Rationale:** Storing `GameUid` and `Region` directly makes `TrackedMatch` self-contained—even notification embed re-rendering on `[Exclude from Stats]` / `[Restore to Stats]` needs no join to `HoyolabAccounts`.
- **Alternatives considered:** Keeping nullable `HoyolabAccountId`/`DiscordUserId` metadata or creating a separate `GameAccounts` lookup table. Both add unnecessary schema coupling for a single string key.

### 2. Authorize stats-inclusion toggles via active `HoyolabAccounts` links matching `GameUid`
- **Decision:** `TrackedMatchService.ToggleStatsInclusionAsync(matchId, requestingDiscordUserId)` authorizes any caller who has a non-deleted (`!IsDeleted`, enforced by `AppDbContext` global query filter) `HoyolabAccount` row with `DiscordUserId == requestingDiscordUserId && GameRoleId == match.GameUid`.
- **Rationale:** Matches stay editable if a player re-links their UID on a new Discord account, while unlinked or unrelated Discord users remain blocked.
- **Alternatives considered:** Leaving toggle buttons unrestricted in shared channels (vulnerable to tampering by other guild members) or keeping a `CreatedByDiscordUserId` column (breaks when switching Discord accounts).

### 3. Position-aware deduplication (`occurrenceIndex`) in `RecordMatchAsync`
- **Decision:** `MatchTrackingProcessor` computes the 1-based `occurrenceIndex` of each newly detected replay within `data.RecentMatches` (ordered oldest-first) by signature count. `TrackedMatchService.RecordMatchAsync` queries existing `TrackedMatches` matching `(GameUid, MatchTimeUtc, GameId, MatchType, IsWin, SelfName, OppositeName)` plus `SelfLineupCardIds`/`OppositeLineupCardIds` ordered by `(CreatedAt, Id)`, and reuses `matchingExisting[occurrenceIndex - 1]` when `matchingExisting.Count >= occurrenceIndex`.
- **Rationale:** Because HoYoLAB `game_id` is not globally unique and two consecutive identical matches can occur within the same minute, simple existence checks would drop the second match. Using `occurrenceIndex` within the current API window preserves consecutive identical matches while deduplicating across concurrent Discord pollers and works uniformly for backfilled rows without requiring a new `MatchSignature` column.

### 4. Preserve user-scoped account resolution for queries and autocomplete
- **Decision:** `TcgTrackSlashCommand`, `DashboardComponentInteraction`, and `UserDashboardService` continue resolving the caller's active or selected `HoyolabAccount`, then pass `account.GameRoleId` to `TrackedMatchService.GetStatsAsync` / `GetRecentHistoryAsync` and `UserDashboardService` queries. `MatchTypeAutocompleteProvider` resolves the caller's linked `GameRoleId` list from `HoyolabAccounts` to query distinct `MatchType` values from `TrackedMatches`.

## Risks / Trade-offs

- **[Risk] Pre-existing duplicate rows if two Discord users already tracked the same UID before migration** → The migration intentionally preserves all valid backfilled rows rather than deleting non-orphan rows, because `GameId` is not unique and identical-minute rows could represent distinct consecutive games.
- **[Risk] Concurrent polling race if two workers or overlapping runs ever poll the same UID simultaneously** → Currently a single `MatchTrackingWorker` polls accounts sequentially inside one `AppDbContext` loop, so `SaveChangesAsync` on the first account is immediately visible to the next.

## Migration Plan

1. Generate migration `UseGameUidForTrackedMatches` via `dotnet ef migrations add UseGameUidForTrackedMatches --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`.
2. In `Up()`, add `GameUid` and `Region` first, backfill both from `HoyolabAccounts` (`GameRoleId`, `Region`), delete any orphaned rows where `GameUid = ''`, then drop the legacy FK, indexes, and `HoyolabAccountId`/`DiscordUserId` columns, and create the new `GameUid` indexes.
3. Apply to target PostgreSQL databases via `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`.
