# Proposal

## Why

Currently, `CardSnapshots` are keyed by `HoyolabAccountId` (a per-link UUID) and `DiscordUserId`, and both `DailySnapshotProcessor` and `VersionSnapshotWorker` query `ActiveHoyolabAccounts` instead of `HoyolabAccounts`. As a result, any linked account that is not currently selected as the user's active account stops receiving daily and version snapshots (and daily reports), and snapshot history is fragmented or duplicated across Discord users or re-links rather than belonging to the in-game Genshin Impact UID itself.

## What Changes

- **BREAKING** Replace `HoyolabAccountId` (including its foreign key to `HoyolabAccounts` and navigation property) on `CardSnapshot` with `GameUid` (`string`, max length 10) and `Region` (`string`, max length 10) to match `TrackedMatch`, and make `DiscordUserId` nullable (`ulong?`): `null` for shared `Daily` and `GameVersion` snapshots, and set to the creating user's `DiscordUserId` for `UserCustom` snapshots.
- Add an EF Core migration to backfill `GameUid` and `Region` from `HoyolabAccounts` (including soft-deleted links), delete orphaned rows without a resolvable `GameUid`, set `DiscordUserId = NULL` for `Daily` and `GameVersion` rows, deduplicate `(GameUid, Name)` (and `(GameUid, DiscordUserId, Name)` for `UserCustom`) keeping the latest snapshot, and index `CardSnapshots` by `(GameUid, Name)` and `(GameUid, CreatedAt)`.
- Update `DailySnapshotProcessor` (including `/api/reports/daily/trigger`) and `VersionSnapshotWorker` to query all non-deleted `HoyolabAccounts` with valid tokens rather than only `ActiveHoyolabAccounts`, deduplicating HoYoLAB API fetches and system snapshot persistence per `GameUid` (with token fallback across linked accounts for the same `GameUid`) while still updating `LastDailyCheckDate` and delivering daily reports for every opted-in `HoyolabAccount`.
- Isolate daily report and daily-change comparisons (`GetPreviousSnapshotAsync` and latest-snapshot checks) to system snapshots (`Daily` and `GameVersion`) per `GameUid`, and scope `UserCustom` creation, listing, autocomplete, and deletion to `(GameUid, DiscordUserId)` while rejecting custom snapshot names that collide with existing `Daily` or `GameVersion` snapshots for that `GameUid`.
- Add an optional `account` UID parameter (with `HoyolabAccountAutocompleteProvider`) to `/card-snapshot daily` so users can enable or disable daily snapshots for non-active linked accounts directly, and update `/dashboard` snapshot queries and player wiki/endpoint descriptions accordingly.
- **Infrastructure:** Schema update to the existing PostgreSQL `CardSnapshots` table via EF Core CLI migration (`dotnet ef`). No new databases, Redis caches, or Aspire AppHost resources are required.

## Capabilities

### New Capabilities

<!-- None: this change updates existing card snapshot and daily report capabilities. -->

### Modified Capabilities

- `card-periodic-stats`: Capture daily and game-version snapshots for all linked `HoyolabAccounts` regardless of active status, store `Daily` and `GameVersion` snapshots by `GameUid`/`Region` (`DiscordUserId = null`) with `GameUid`-level deduplication, scope `UserCustom` snapshots to `(GameUid, DiscordUserId)` while rejecting collisions with system snapshot names, and add an optional `account` parameter to `/card-snapshot daily`.
- `card-daily-thread-report`: Deliver daily reports for all opted-in `HoyolabAccounts` (including non-active accounts and multiple links sharing a `GameUid`), compare daily deltas against the previous system snapshot for that `GameUid`, and support non-active accounts in `/api/reports/daily/trigger`.

## Impact

- **Core entities & DbContext (`src/GitcgNetCord.Core`)**: `CardSnapshot`, `HoyolabAccount`, and `AppDbContext`.
- **EF Core migrations (`src/GitcgNetCord.MainApp/Migrations`)**: New migration replacing `HoyolabAccountId` with `GameUid`/`Region` and nullable `DiscordUserId` on `CardSnapshots`, including SQL backfill, orphan cleanup, and deduplication.
- **Workers, services & endpoints (`src/GitcgNetCord.MainApp`)**: `CardSnapshotService`, `DailySnapshotProcessor`, `VersionSnapshotWorker`, `DailyReportDeliveryService`, `UserDashboardService`, and `DailyReportEndpoints`.
- **Discord commands & autocomplete (`src/GitcgNetCord.MainApp`)**: `CardSnapshotSlashCommand`, `CardSlashCommand`, `CardSnapshotAutocompleteProvider`, and `DashboardComponentInteraction`.
- **Documentation & tests (`docs/wiki`, `tests/GitcgNetCord.MainApp.Tests`)**: `Card-Stats-and-Reports.md`, `Card-Stats-and-Reports-vi.md`, `CardSnapshotServiceTests`, `DailySnapshotProcessorTests`, `UserDashboardServiceTests`, `DashboardInteractionsTests`, and new tests for `VersionSnapshotWorker` and `/card-snapshot daily` targeting non-active accounts.
