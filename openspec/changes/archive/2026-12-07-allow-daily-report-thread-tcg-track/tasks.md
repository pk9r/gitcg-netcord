# Tasks

## 1. Thread Subscription Authorization

- [x] 1.1 Update `TcgTrackSlashCommand.CanManageThreadSubscriptionAsync` in `src/GitcgNetCord.MainApp/Commands/Slash/TcgTrackSlashCommand.cs` with an `internal static` scalar overload accepting `(MatchTrackingDestinationService, DiscordDailyReportService, ulong threadId, ulong? threadOwnerId, ulong discordUserId)` that returns `true` when `threadOwnerId == discordUserId`, `await destinationService.IsUserSubscriberAsync(threadId, discordUserId)` is `true`, or `await reportService.IsUserSubscriberAsync(threadId, discordUserId)` is `true`, and verify the `GuildThread` overload delegates to it.
- [x] 1.2 Inject `DiscordDailyReportService` into `TcgTrackSlashCommand.SubscribeAsync` and `TcgTrackSlashCommand.UnsubscribeAsync` in `src/GitcgNetCord.MainApp/Commands/Slash/TcgTrackSlashCommand.cs`, pass it to `CanManageThreadSubscriptionAsync`, and update the shared English permission error message to `"Only the owner or an existing subscriber of this thread can manage subscriptions here."`; verify `dotnet build src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj --no-restore` succeeds with zero errors.

## 2. Unit Tests & Documentation

- [x] 2.1 Add xUnit tests in `tests/GitcgNetCord.MainApp.Tests/TcgTrackCommandsTests.cs` covering `CanManageThreadSubscriptionAsync` for: Discord thread owner, active match-tracking subscriber, active daily-report subscriber on a bot-owned thread, disabled daily-report subscriber (`IsEnabled = false`), and unrelated user; verify all new tests pass.
- [x] 2.2 Update the `/tcg-track subscribe` description in `docs/wiki/TCG-Match-Tracking.md` and `docs/wiki/TCG-Match-Tracking-vi.md` to note that active subscribers of a bot-created daily report thread can manage `/tcg-track` subscriptions in that thread; verify both files remain consistent.
- [x] 2.3 Run the scoped test suite via `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` (stopping `aspire resource main stop` first if `aspire ps` shows an active AppHost, then restarting afterwards) and verify all tests pass.

## Workflow follow-up

- Review the completed diff against `openspec/changes/allow-daily-report-thread-tcg-track/specs/tcg-match-tracking/spec.md` and archive the change once verified.
