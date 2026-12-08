# Design

## Context

`CardSnapshots` currently stores `HoyolabAccountId` (`Guid?`, foreign key to `HoyolabAccounts` with `DeleteBehavior.SetNull`) and non-nullable `DiscordUserId` (`ulong`), and `HoyolabAccount` exposes an `ICollection<CardSnapshot>` navigation property. Meanwhile, `DailySnapshotProcessor` and `VersionSnapshotWorker` query `dbContext.ActiveHoyolabAccounts` rather than `dbContext.HoyolabAccounts`, causing non-active linked accounts to stop receiving daily snapshots, version snapshots, and daily reports, and coupling snapshot ownership to a per-link `HoyolabAccount` row rather than the in-game `GameUid` (see `proposal.md` for motivation).

## Goals / Non-Goals

**Goals:**
- Decouple `CardSnapshot` from `HoyolabAccounts` by replacing `HoyolabAccountId` with `GameUid` (`varchar(10)`) and `Region` (`varchar(10)`), matching `TrackedMatch`.
- Share `Daily` and `GameVersion` snapshots per `GameUid` (`DiscordUserId = null`) while keeping `UserCustom` snapshots scoped to `(GameUid, DiscordUserId)` so they survive unlinking/re-linking and remain isolated per creator.
- Execute `DailySnapshotProcessor` (automated worker and `/api/reports/daily/trigger`) and `VersionSnapshotWorker` across all non-deleted `HoyolabAccounts` with valid tokens, deduplicating HoYoLAB API polling per `GameUid` (with credential fallback) while still updating `LastDailyCheckDate` and delivering reports to each opted-in account's subscriptions.
- Allow `/card-snapshot daily` to target any linked account owned by the caller via an optional `account` UID parameter with autocomplete.
- Backfill, clean up orphans, deduplicate existing `CardSnapshots`, and update indexes exclusively via an EF Core CLI migration (`dotnet ef`).

**Non-Goals:**
- Adding an optional `account` parameter to `/card`, `/card-snapshot save`, `/card-snapshot list`, or `/card-snapshot delete` (these remain scoped to the user's active account).
- Allowing unlinked Discord users to query or manage snapshots for arbitrary UIDs.
- Executing any schema migration or DDL at application startup (`Program.cs` or background workers).

## Decisions

### 1. Domain Model & DbContext Configuration (`src/GitcgNetCord.Core`)
- **Decision:** Remove `HoyolabAccountId`, the `HoyolabAccount` navigation property on `CardSnapshot`, and `HoyolabAccount.CardSnapshots`. Add `GameUid` (`HasMaxLength(10)`) and `Region` (`HasMaxLength(10)`) to `CardSnapshot`, and change `DiscordUserId` to `ulong?` (`null` for `SnapshotType.Daily` and `SnapshotType.GameVersion`; non-null for `SnapshotType.UserCustom`). Index `CardSnapshots` by `(GameUid, Name)` and `(GameUid, CreatedAt)`.
- **Rationale:** Storing `GameUid` and `Region` directly makes snapshots self-contained like `TrackedMatch` and preserves history across account removal/re-linking. Making `DiscordUserId` nullable cleanly separates shared system snapshots (`DiscordUserId == null`) from user-owned custom snapshots (`DiscordUserId != null`) without adding a separate table.
- **Alternatives considered:**
  - *Moving `UserCustom` to a separate table or removing `DiscordUserId` completely:* Rejecting per-user isolation on `UserCustom` would let one user overwrite or delete another user's custom milestones on a shared UID; splitting tables adds unnecessary joins for `/card` range and chart queries.
  - *Using sentinel `0` instead of `null` for system snapshots:* Nullable `ulong?` makes ownership explicit in queries and supports PostgreSQL filtered unique semantics if needed.

### 2. Service Layer Scoping & Name-Collision Guard (`CardSnapshotService`)
- **Decision:** Update `CardSnapshotService` (`src/GitcgNetCord.MainApp/Entities/Repositories/CardSnapshotService.cs`) to accept `string gameUid` (plus `string region` on save) instead of `Guid hoyolabAccountId`:
  - **User-facing lookups** (`GetSnapshotByNameAsync`, `GetSnapshotsForAccountAsync`, `GetEarliestSnapshotAsync`, `GetSnapshotsInRangeAsync`) take `(string gameUid, ulong discordUserId, ...)` and filter `x.GameUid == gameUid && (x.SnapshotType != SnapshotType.UserCustom || x.DiscordUserId == discordUserId)`.
  - **System-only lookups** (`GetSystemSnapshotByNameAsync`, `GetLatestSystemSnapshotAsync`) filter `x.GameUid == gameUid && x.SnapshotType != SnapshotType.UserCustom` so `Daily` persistence checks and `DailyReportDeliveryService.GetPreviousSnapshotAsync` never treat a `UserCustom` snapshot as the daily baseline.
  - **`SaveSnapshotAsync`** rejects `UserCustom` writes when a `Daily` or `GameVersion` snapshot with the same name (case-insensitive) already exists on `gameUid`, preventing `/card` name-lookup ambiguity and protecting system milestones from being overwritten. When `UserCustom` does not collide with a system snapshot, upsert matches `(gameUid, discordUserId, name.ToLower())` with `SnapshotType == SnapshotType.UserCustom`.
  - **`DeleteSnapshotAsync`** restricts deletion to `x.GameUid == gameUid && x.SnapshotType == SnapshotType.UserCustom && x.DiscordUserId == discordUserId && x.Name.ToLower() == name.ToLower()`.
- **Rationale:** Separating system-only queries from user-scoped queries eliminates subtle cross-contamination between `UserCustom` milestones and automated daily diffs, while preserving `/card`'s single-name lookup UX.

### 3. Background Workers & Multi-Link `GameUid` Deduplication (`DailySnapshotProcessor`, `VersionSnapshotWorker`, `DailyReportDeliveryService`)
- **Decision:**
  - Query `dbContext.HoyolabAccounts` (respecting the `!IsDeleted` global query filter) filtered by `Token != string.Empty` (plus `IsDailySnapshotEnabled` when `request.Uid` is empty in `DailySnapshotProcessor`), ordered deterministically by `Id`.
  - Group candidate accounts by `GameRoleId` (`GameUid`) before calling `HoyolabHttpClientService.GetGcgCardListAsync`.
  - In **`VersionSnapshotWorker`**: for each `GameUid` group, iterate linked accounts until one fetch succeeds, persist a single `SnapshotType.GameVersion` snapshot (`GameUid`, `Region`, `DiscordUserId = null`), and move to the next `GameUid` with `AccountThrottleDelay`.
  - In **`DailySnapshotProcessor`**: for each `GameUid` group, compute the server `localGameDate` and determine which accounts in the group are due (`request.ForceUpdate || account.LastDailyCheckDate != localGameDateOnly`). If any account is due:
    1. Check `GetSystemSnapshotByNameAsync(gameUid, snapshotName)`.
    2. Fetch `GetGcgCardListAsync` once for the `GameUid`, falling back to the next account's credentials in the group if a call fails (recording per-account errors only if all credentials fail or for the failing credential if fallback succeeds for others).
    3. Persist or update the shared `Daily` snapshot (`DiscordUserId = null`) only if `shouldPersistSnapshot` (`existing != null || latestSystemSnapshot == null || totalGames != latestSystemSnapshot.TotalGames`) and `(!existing || request.ForceUpdate)`. When `existing != null && !request.ForceUpdate`, reuse `existing` without overwriting it.
    4. For every due `HoyolabAccount` in the `GameUid` group whose fetch/fallback succeeded, set `account.LastDailyCheckDate = localGameDateOnly`, persist changes, and invoke `DailyReportDeliveryService.DeliverReportsAsync` using that account's own `Id` (for `DiscordDailyReportThreads`) and `GameRoleId` (for `GetPreviousSnapshotAsync`).
- **Rationale:** Grouping by `GameUid` avoids redundant HoYoLAB API calls and duplicate `CardSnapshots` rows when multiple Discord users link the same UID, prevents a skipped duplicate snapshot from starving a second user's daily report delivery, and provides automatic credential resilience.

### 4. NetCord Command Modules & Dashboard Read Models
- **Decision:**
  - In `CardSnapshotSlashCommand.DailyAsync`, add `[SlashCommandParameter(AutocompleteProviderType = typeof(HoyolabAccountAutocompleteProvider))] string? account = null`, resolving the active account when omitted or matching from `HoyolabAccountService.GetHoyolabAccountsAsync(context.User.Id)` when provided (consistent with `ReportSubscribeAsync` and `TcgTrackSlashCommand`).
  - Update `CardSlashCommand`, `CardSnapshotSlashCommand` (`SaveAsync`, `ListAsync`, `DeleteAsync`), `CardSnapshotAutocompleteProvider`, `DashboardComponentInteraction`, and `UserDashboardService` to pass `account.GameRoleId` (+ `account.Region` and `discordUserId`) to `CardSnapshotService` and `CardSnapshots` queries, matching how `UserDashboardService` already queries `TrackedMatches` by `GameUid`.
  - Update stale `"active account"` wording in `DailySnapshotProcessor` empty-result messages, `DailyReportEndpoints` OpenAPI description, and player wiki docs (`docs/wiki/Card-Stats-and-Reports.md` and `docs/wiki/Card-Stats-and-Reports-vi.md`).

## Risks / Trade-offs

- **[Risk] Existing database contains `CardSnapshots` with duplicate `(GameUid, Name)` across multiple Discord links or orphaned `HoyolabAccountId IS NULL` rows** → The EF Core migration backfills `GameUid`/`Region` from `HoyolabAccounts` (using `IgnoreQueryFilters`-equivalent raw SQL table join covering soft-deleted rows), deletes rows whose `GameUid = ''`, sets `DiscordUserId = NULL` for `Daily`/`GameVersion`, and deduplicates both system rows by `(GameUid, LOWER(Name))` and custom rows by `(GameUid, DiscordUserId, LOWER(Name))` keeping the newest `CreatedAt` (`Id` tie-breaker).
- **[Risk] Two accounts sharing a `GameUid` could hypothetically have different `Region` strings if data was corrupted** → Grouping by `GameRoleId` uses the succeeding credential's `Region`, and all queries key on `GameUid` (`varchar(10)`).
- **[Risk] Increased HoYoLAB API calls per worker cycle when users have many opted-in non-active accounts** → `DailySnapshotProcessor` already checks `LastDailyCheckDate == localGameDateOnly` (at most one check per server day) and applies `AccountThrottleDelay` (1.5s) between `GameUid` groups; deduplicating by `GameUid` further reduces duplicate calls across shared UIDs.

## Migration Plan

1. Update `CardSnapshot`, `HoyolabAccount`, and `AppDbContext` in `src/GitcgNetCord.Core`.
2. Generate EF Core migration via `dotnet ef migrations add UseGameUidForCardSnapshots --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`.
3. Edit the generated migration `Up()` to add `GameUid`/`Region`, alter `DiscordUserId` to nullable, run idempotent PostgreSQL backfill + orphan deletion + `DiscordUserId` nulling + duplicate cleanup SQL before dropping `FK_CardSnapshots_HoyolabAccounts_HoyolabAccountId`, old indexes, and `HoyolabAccountId`, and creating the new `GameUid` indexes.
4. Apply migration to PostgreSQL via `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` (with Aspire `main` resource stopped if running).
5. Rollback path: restore database backup taken prior to `dotnet ef database update` (since orphan deletion and deduplication in `Up()` are destructive).
