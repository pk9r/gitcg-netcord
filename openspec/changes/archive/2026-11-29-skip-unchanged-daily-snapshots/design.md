# Design

## Context

See `proposal.md` for motivation. Currently, `DailySnapshotWorker` invokes `DailySnapshotProcessor` every 15 minutes, which checks for an existing `CardSnapshot` named `daily-yyyyMMdd`. When absent, it queries HoYoLAB, persists a new `CardSnapshot` unconditionally, and invokes `DailyReportDeliveryService.DeliverReportsAsync`.

Key constraints:
- All database schema updates must use EF Core CLI migrations (`dotnet ef`); startup code must never run runtime migrations.
- `DailyReportDeliveryService.DeliverReportsAsync` relies on comparing a `currentSnapshot` against the most recent prior persisted `CardSnapshot` (`CreatedAt < currentSnapshot.CreatedAt` and `Id != currentSnapshot.Id`), and `GetSnapshotGameDate` parses `daily-yyyyMMdd` from `Name`.
- All user-facing Discord embed text must remain in English.

## Goals / Non-Goals

**Goals:**
- Prevent persisting redundant `CardSnapshot` rows on days when `TotalGames` equals the account's latest persisted snapshot.
- Prevent `DailySnapshotWorker` from re-fetching HoYoLAB every 15 minutes on idle days by recording the last checked server game date on `HoyolabAccount`.
- Preserve daily report delivery on zero-match days without corrupting delta calculations against older snapshots.
- Keep zero-match notice phrasing consistent with single-day vs. multi-day `Period` headers.

**Non-Goals:**
- Cleaning up or merging historical `daily-*` snapshots already persisted in PostgreSQL.
- Changing `/card` command behavior, `ICardStatsCalculator`, or `CardSnapshotAutocompleteProvider` filtering rules.
- Adding new Aspire AppHost resources, caches, or background workers.

## Decisions

### 1. Store `LastDailyCheckDate` (`DateOnly?`) on `HoyolabAccount`
- **Choice**: Add `public DateOnly? LastDailyCheckDate { get; set; }` to `HoyolabAccount` (mapped as nullable PostgreSQL `date` in `AppDbContext`) rather than creating placeholder/marker rows in `CardSnapshots`.
- **Rationale**: Keeps `CardSnapshots` strictly as meaningful data milestones and avoids polluting snapshot queries, counts in `/card-snapshot list`, and autocomplete providers. `DateOnly` maps cleanly to `localGameDate` without timezone ambiguity.
- **Alternative considered**: Adding an `EndDate` range field on `CardSnapshot` and mutating prior snapshots in-place. Rejected because it complicates `GetSnapshotGameDate` parsing, risks mutating `GameVersion` or `UserCustom` milestones, and requires rewriting snapshot names/metadata.
- **Idempotency check**: In `DailySnapshotProcessor`, when `!request.ForceUpdate`, skip if `account.LastDailyCheckDate == DateOnly.FromDateTime(localGameDate)` OR a snapshot named `daily-yyyyMMdd` already exists (preserving backward compatibility for accounts checked on the rollout day before `LastDailyCheckDate` is populated). Update `LastDailyCheckDate` after HoYoLAB data is fetched and evaluated so transient HoYoLAB API errors still retry on the next 15-minute tick.

### 2. Compare `TotalGames` against the latest persisted snapshot of any type
- **Choice**: Add a read-only `GetLatestSnapshotAsync(Guid hoyolabAccountId, CancellationToken)` method (using `AsNoTracking()`) on `CardSnapshotService` ordered by `CreatedAt` descending, and skip saving when `latestSnapshot != null && totalGames == latestSnapshot.TotalGames` (provided today's `daily-yyyyMMdd` does not already exist under `ForceUpdate`).
- **Rationale**: Checking against the latest snapshot regardless of `SnapshotType` (`Daily`, `GameVersion`, or `UserCustom`) aligns with `DailyReportDeliveryService`, which also computes deltas from the latest prior snapshot of any type. Comparing `TotalGames` directly matches the user's criterion and avoids deep JSONB dictionary comparisons.
- **Baseline guarantee**: When `latestSnapshot == null` (new account with no snapshots), the system always saves `daily-yyyyMMdd` as the baseline even if `TotalGames == 0`.
- **ForceUpdate handling**: When `ForceUpdate == true` and a `daily-yyyyMMdd` row was already created earlier in the same day (e.g., matches played earlier), `SaveSnapshotAsync` updates that row as before; if no `daily-yyyyMMdd` row exists and `totalGames == latestSnapshot.TotalGames`, it still skips persisting a duplicate row while re-delivering the report.

### 3. Pass an unsaved transient `CardSnapshot` to `DailyReportDeliveryService` on skipped days
- **Choice**: When persistence is skipped, construct an in-memory `CardSnapshot` (`Id = Guid.Empty`, `Name = snapshotName`, `SnapshotType = SnapshotType.Daily`, `CreatedAt = nowUtc`, `TotalGames = totalGames`, `TotalWins = totalWins`, `CardData = cardData`) and pass it to `DeliverReportsAsync` without adding it to `AppDbContext`.
- **Rationale**: `DeliverReportsAsync` queries `x.HoyolabAccountId == account.Id && x.Id != currentSnapshot.Id && x.CreatedAt < currentSnapshot.CreatedAt` and parses `currentSnapshot.Name` (`daily-yyyyMMdd`) in `GetSnapshotGameDate`. Passing a transient instance with `Id = Guid.Empty` and `CreatedAt = nowUtc` prevents accidentally selecting an older persisted snapshot as `currentSnapshot` and keeps `DailyReportDeliveryService`'s public contract intact.
- **Alternative considered**: Refactoring `DeliverReportsAsync` to accept nullable/separate raw stats DTOs. Rejected as unnecessary churn across callers and existing unit tests.

### 4. Context-aware zero-match notice in `BuildDailyReportEmbed`
- **Choice**: Compute `dayDiff` when `previousSnapshot != null` and select:
  - `"No matches were recorded during this period."` when `previousSnapshot != null && dayDiff > 1`
  - `"No matches were recorded for this server day."` otherwise (`previousSnapshot == null` or `dayDiff <= 1`).
- **Rationale**: After two or more consecutive idle days without persisted snapshots, `Period` displays `YYYY-MM-DD ~ YYYY-MM-DD (N days)`. Matching the notice wording avoids contradicting the multi-day period header while preserving existing single-day expectations.

## Risks / Trade-offs

- **[Risk] `LastDailyCheckDate` updated before Discord delivery fails** → *Mitigation*: Keeping HoYoLAB check tracking decoupled from Discord thread delivery prevents hammering the HoYoLAB API every 15 minutes when a single Discord channel is unreachable; inaccessible threads are already auto-disabled by `DailyReportDeliveryService`.
- **[Risk] Clock/rollout boundary on deployment day** → *Mitigation*: Retaining the `GetSnapshotByNameAsync(account.Id, snapshotName)` check alongside `LastDailyCheckDate` ensures accounts that already captured `daily-yyyyMMdd` prior to the migration are not re-processed on the same day.
- **[Trade-off] No `daily-yyyyMMdd` entries in `/card` autocomplete for idle days** → *Accepted*: Matches the chosen deduplication model; querying from the last active snapshot produces the exact same stats because zero matches occurred on idle days.

## Migration Plan

1. Add `LastDailyCheckDate` (`DateOnly?`) to `HoyolabAccount` and configure it if needed in `AppDbContext`.
2. Generate an EF Core migration using `dotnet ef migrations add AddLastDailyCheckDateToHoyolabAccount --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`.
3. Apply the migration out-of-band via `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`.
4. Rollback: Revert migration with `dotnet ef database update <PreviousMigration>` and redeploy prior binaries; existing `CardSnapshots` remain unaffected.
