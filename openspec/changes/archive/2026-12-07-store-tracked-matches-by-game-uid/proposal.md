# Proposal

## Why

Currently, `TrackedMatches` persists match records keyed by `HoyolabAccountId` (a per-link UUID) and `DiscordUserId`. When a player switches Discord accounts, shares a game UID across Discord accounts, or removes and re-links an account on another Discord profile, tracked match history and statistics are fragmented or duplicated rather than belonging to the in-game Genshin Impact UID itself.

## What Changes

- **BREAKING** Replace `HoyolabAccountId` and `DiscordUserId` on `TrackedMatch` with `GameUid` (`string`, max length 10) and `Region` (`string`, max length 10), and index `TrackedMatches` by `(GameUid, MatchTimeUtc)` and `(GameUid, IsStatsIncluded, MatchTimeUtc)`.
- Backfill existing `TrackedMatches` records in PostgreSQL from `HoyolabAccounts` (`GameRoleId`, `Region`)—including soft-deleted accounts—and remove any orphaned records without a resolvable `GameUid` before dropping the legacy columns and foreign key.
- Deduplicate match recording per `GameUid` when multiple Discord users link and poll the same game UID simultaneously, reusing the existing `TrackedMatch` record while still delivering notifications to each subscriber's destinations and preserving consecutive identical matches within the same minute.
- Authorize interactive `[Exclude from Stats]` / `[Restore to Stats]` toggles for any Discord user with an active (non-deleted) `HoyolabAccount` linked to the match's `GameUid`, and render notification embeds directly from `TrackedMatch.GameUid` and `TrackedMatch.Region`.
- Query tracked match statistics, recent match history, `/dashboard` match summaries, and `matchType` autocomplete candidates by `GameUid` (`HoyolabAccount.GameRoleId`) while preserving user-scoped account resolution on slash commands and dashboard actions.
- **Infrastructure:** Schema update to the existing PostgreSQL `TrackedMatches` table via EF Core CLI migration (`dotnet ef`). No new databases, Redis caches, or Aspire AppHost resources are required.

## Capabilities

### New Capabilities

<!-- None: this change updates the existing TCG match-tracking capability. -->

### Modified Capabilities

- `tcg-match-tracking`: Store tracked matches by in-game `GameUid` and `Region` independent of Discord user/account UUIDs, deduplicate shared-UID match persistence while delivering to all tracking users' destinations, authorize stats-inclusion toggles for any active Discord user linked to that `GameUid`, and query stats/history/autocomplete by `GameUid`.

## Impact

- **Core entities, DbContext & services (`src/GitcgNetCord.Core`)**: `TrackedMatch`, `HoyolabAccount`, `AppDbContext`, `TrackedMatchService`, and `MatchTrackingProcessor`.
- **EF Core migrations (`src/GitcgNetCord.MainApp/Migrations`)**: Migration `20261207161114_UseGameUidForTrackedMatches` with SQL backfill and orphan cleanup.
- **Discord bot commands, interactions & dashboard (`src/GitcgNetCord.MainApp`)**: `TcgTrackSlashCommand`, `TcgTrackToggleComponentInteraction`, `DashboardComponentInteraction`, `UserDashboardService`, and `MatchTypeAutocompleteProvider`.
- **Tests (`tests/GitcgNetCord.MainApp.Tests`)**: Updated unit tests for UID-keyed storage, shared-UID deduplication, consecutive identical match preservation, and linked-user toggle authorization.
