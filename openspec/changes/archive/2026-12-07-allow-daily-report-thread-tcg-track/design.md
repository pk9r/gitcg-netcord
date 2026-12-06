# Design

## Context

See [proposal.md](proposal.md) for motivation. Currently, [`TcgTrackSlashCommand.CanManageThreadSubscriptionAsync`](../../../src/GitcgNetCord.MainApp/Commands/Slash/TcgTrackSlashCommand.cs) only checks:
1. `thread.OwnerId == discordUserId`
2. `MatchTrackingDestinationService.IsUserSubscriberAsync(thread.Id, discordUserId)`

Because [`DailyReportDestinationComponentInteraction.SelectChannelAsync`](../../../src/GitcgNetCord.MainApp/Commands/Interactions/DailyReportDestinationComponentInteraction.cs) creates daily-report threads via `client.Rest.CreateGuildThreadAsync`, Discord assigns the bot's user ID to `thread.OwnerId`, while recording the user in `DiscordDailyReportThreads` via `DiscordDailyReportService.SubscribeThreadAsync`. Both `MatchTrackingDestinationService` and `DiscordDailyReportService` are already registered as scoped services in DI and share `AppDbContext`.

## Goals / Non-Goals

**Goals:**
- Allow active subscribers in `DiscordDailyReportThreads` (`IsEnabled == true`) for a given thread to manage `/tcg-track subscribe` and `/tcg-track unsubscribe` in that thread, even when `thread.OwnerId` is the bot.
- Keep `MatchTrackingDestinationService.IsUserSubscriberAsync` semantics strictly scoped to `MatchTrackingDestinations`.
- Keep authorization logic cleanly unit-testable in `TcgTrackCommandsTests` without constructing NetCord's `GuildThread` model.
- Preserve all existing channel approval (`IsApprovedParentChannelAsync`) and cross-user isolation checks.

**Non-Goals:**
- No EF Core schema changes or database migrations (no new tables or columns).
- No changes to `thread.OwnerId` trust for arbitrary bot-created threads unrelated to daily reports (e.g., duel or card-code threads).
- No changes to `/card-snapshot report` commands or automated thread creation flows.

## Decisions

### Decision 1: Reuse `DiscordDailyReportService.IsUserSubscriberAsync` inside `TcgTrackSlashCommand`
- **Choice**: Inject `DiscordDailyReportService` (already registered as scoped in `Extensions.cs`) into `TcgTrackSlashCommand.SubscribeAsync` and `TcgTrackSlashCommand.UnsubscribeAsync`, and check `reportService.IsUserSubscriberAsync(thread.Id, context.User.Id)` inside `CanManageThreadSubscriptionAsync` after `thread.OwnerId` and `destinationService.IsUserSubscriberAsync`.
- **Rationale**: Avoids duplicating the `dbContext.DiscordDailyReportThreads.AnyAsync(...)` query in `MatchTrackingDestinationService` and keeps `MatchTrackingDestinationService.IsUserSubscriberAsync` single-purpose. Short-circuiting preserves zero extra DB queries when `thread.OwnerId == discordUserId` or when the user is already a match-tracking subscriber.
- **Alternatives considered**:
  1. *Check `thread.OwnerId == botUserId`*: Rejected because any guild member could hijack another user's bot-created daily-report thread.
  2. *Add a `ThreadOwner` tracking table*: Rejected as unnecessary schema/migration overhead when `DiscordDailyReportThreads` already tracks the authorized user per bot-created report thread.

### Decision 2: Extract a pure scalar overload of `CanManageThreadSubscriptionAsync` for unit testing
- **Choice**: Keep `CanManageThreadSubscriptionAsync(MatchTrackingDestinationService, DiscordDailyReportService, GuildThread, ulong)` as a thin wrapper delegating to an `internal static` overload taking `(MatchTrackingDestinationService, DiscordDailyReportService, ulong threadId, ulong? threadOwnerId, ulong discordUserId)`.
- **Rationale**: NetCord's `GuildThread` is not trivially instantiable in unit tests; testing the scalar overload directly against an EF Core `InMemory` `AppDbContext` verifies every branch (owner match, active match-tracking subscriber, active daily-report subscriber, disabled daily-report subscriber, and unrelated user).

### Decision 3: Update permission error copy in `TcgTrackSlashCommand`
- **Choice**: Change `"Only the owner or an existing match-tracking subscriber of this thread can manage subscriptions here."` in both `SubscribeAsync` and `UnsubscribeAsync` (or via a shared constant) to `"Only the owner or an existing subscriber of this thread can manage subscriptions here."`
- **Rationale**: Eliminates inaccurate wording when daily-report subscribers are also authorized, keeps English-only UI consistency, and avoids duplicating the string literal across two handlers.

## Risks / Trade-offs

- **User unsubscribes all daily reports before subscribing match tracking** → If a user removes all `DiscordDailyReportThreads` entries in a bot-created thread (or delivery disables them with `IsEnabled = false`) *before* ever running `/tcg-track subscribe`, neither table has an active row for them, so they would need to re-subscribe daily reports or create a new thread. Accepted as an intentional boundary of avoiding a separate thread-ownership table.
- **Multiple daily-report subscribers in one thread** → Any active subscriber recorded in `DiscordDailyReportThreads` for that thread can manage match-tracking subscriptions there, matching existing `/card-snapshot report` semantics.
