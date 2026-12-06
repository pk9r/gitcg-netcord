# Proposal

## Why

The daily snapshot worker currently persists a new `CardSnapshot` row (including its `CardData` JSONB payload) every server day even when an account has played zero new matches since the previous snapshot. Over time, idle days accumulate redundant identical snapshot rows in PostgreSQL and clutter snapshot history without adding diagnostic value.

## What Changes

- **Skip persisting unchanged daily snapshots**: During daily snapshot processing, compare the fetched `TotalGames` against the account's latest existing snapshot (`CardSnapshot` ordered by `CreatedAt` descending). If a prior snapshot exists and `TotalGames` has not changed, skip creating a new `CardSnapshot` row; only persist `daily-yyyyMMdd` when no prior snapshot exists (baseline) or `TotalGames` differs from the latest snapshot.
- **Track daily check date on `HoyolabAccount`**: Add a nullable `LastDailyCheckDate` column (`DateOnly?`) on `HoyolabAccount` so the 15-minute `DailySnapshotWorker` loop knows today's server game date has already been checked without re-querying HoYoLAB, even when no `daily-yyyyMMdd` row was persisted. (Keep existing `daily-yyyyMMdd` lookup as fallback.)
- **Preserve daily report delivery with period-accurate zero-match notice**: Still deliver daily reports to subscribed Discord threads and DMs on zero-match days using an unsaved transient `CardSnapshot` representation of the current server game date so delta calculations compare against the last persisted snapshot. Update the zero-match notice in `DailyReportDeliveryService.BuildDailyReportEmbed` to `"No matches were recorded during this period."` when the span covers multiple days (`dayDiff > 1`), while keeping `"No matches were recorded for this server day."` for single-day or baseline reports.
- **Forward-only behavior**: Apply deduplication only to future daily snapshot runs; existing historical `daily-*` snapshots remain untouched.

## Capabilities

### New Capabilities

<!-- None -->

### Modified Capabilities

- `card-periodic-stats`: Update `Periodic daily snapshot capture for opt-in accounts` so unchanged consecutive daily checks (`TotalGames` equal to the latest prior snapshot) skip persisting duplicate `CardSnapshot` rows while recording the checked server date to avoid repeated polling.
- `card-daily-thread-report`: Update `Automated daily thread report delivery` so zero-match daily reports continue to be delivered even when the current day's snapshot is not persisted, and render a period-appropriate notice when the span covers multiple days.

## Impact

- **Database / Infrastructure**: Requires an EF Core migration adding `LastDailyCheckDate` (`date`, nullable) to `HoyolabAccounts` in PostgreSQL. No new Aspire AppHost resources, external services, or caches are required.
- **Domain & Repositories**: `HoyolabAccount`, `AppDbContext`, `CardSnapshotService` (or helper query for latest snapshot).
- **Workers & Delivery Services**: `DailySnapshotProcessor`, `DailyReportDeliveryService` (and unit tests in `GitcgNetCord.MainApp.Tests`).
- **User-Facing Commands**: No breaking changes to slash command signatures; `/card` autocomplete naturally surfaces only dates where match counts changed going forward.
