# Proposal

## Why

When a user sets up daily TCG card reports using the interactive **"Create Server Thread"** flow, the bot creates the Discord thread on their behalf (`DailyReportDestinationComponentInteraction.SelectChannelAsync`). As a result, Discord records the bot's user ID—not the player's—as `thread.OwnerId`, while storing the player's ownership/subscription in `DiscordDailyReportThreads`. Because `/tcg-track subscribe` and `/tcg-track unsubscribe` currently only allow `thread.OwnerId` or an existing active row in `MatchTrackingDestinations`, the player is locked out of subscribing to match tracking in their own bot-created daily report thread (`"Only the owner or an existing match-tracking subscriber of this thread can manage subscriptions here."`).

## What Changes

- Expand thread subscription management authorization in `/tcg-track subscribe` and `/tcg-track unsubscribe` so that an active subscriber in `DiscordDailyReportThreads` for that thread is also permitted to manage match-tracking subscriptions in that thread, alongside the Discord thread owner (`thread.OwnerId`) and existing active match-tracking subscribers (`MatchTrackingDestinations`).
- Preserve existing security boundaries: other server members who are neither the thread owner nor an active subscriber (daily report or match tracking) in that thread remain denied, and approved parent report channel validation continues to apply on subscribe.
- Update the English permission denial message in `TcgTrackSlashCommand` to accurately reflect authorized thread subscribers rather than only "existing match-tracking subscriber".
- Add unit tests covering bot-created daily report thread authorization (positive for active daily-report subscriber, negative for unrelated user or disabled daily-report subscription).

## Capabilities

### New Capabilities

### Modified Capabilities
- `tcg-match-tracking`: Expand `Manage match tracking notification destinations` thread authorization so active daily-report thread subscribers (`DiscordDailyReportThreads`) can subscribe and unsubscribe match-tracking notifications in bot-created daily report threads.

## Impact

- **Code**: `src/GitcgNetCord.MainApp/Commands/Slash/TcgTrackSlashCommand.cs`, `src/GitcgNetCord.MainApp/Entities/Repositories/MatchTrackingDestinationService.cs` (and/or `DiscordDailyReportService`), and `tests/GitcgNetCord.MainApp.Tests/TcgTrackCommandsTests.cs`.
- **Infrastructure & Database**: No new infrastructure requirements (no new databases, caches, Aspire AppHost resources, or EF Core schema migrations). The check reuses the existing `DiscordDailyReportThreads` entity in `AppDbContext`.
- **User-Facing Strings**: Minor English permission error copy refinement in `TcgTrackSlashCommand`.
