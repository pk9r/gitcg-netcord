# Tasks

## 1. Dashboard State Aggregation & Domain Service

- [x] 1.1 Create `UserDashboardState` models and `UserDashboardService` in `GitcgNetCord.MainApp` (registered in DI) to aggregate linked accounts, active account, snapshot counts/recent snapshots, daily report subscriptions, match-tracking status/destinations/counts, and guild-approved report/match channels using `AsNoTracking()` EF Core queries without calling HoYoLAB APIs. Verify via unit tests in `tests/GitcgNetCord.MainApp.Tests/UserDashboardServiceTests.cs` covering unlinked users, single/multi-account users, and guild vs DM context filtering.

## 2. Shared Feature Helpers & Components V2 Builders

- [x] 2.1 Extract reusable core execution and message/render helpers from `HoyolabAccountsSlashCommand`, `CardSlashCommand`, `CardSnapshotSlashCommand`, `TcgSlashCommand`, and `TcgTrackSlashCommand` (keeping existing slash command behavior unchanged) so both slash commands and `/dashboard` interactions share account switching, snapshot save/delete/toggle, match-tracking toggle/subscription, and stats/replays rendering. Verify existing tests in `tests/GitcgNetCord.MainApp.Tests` continue passing.
- [x] 2.2 Implement `UserDashboardComponentBuilder` to construct English-only Discord Components V2 payloads (`MessageFlags.Ephemeral | MessageFlags.IsComponentsV2`) for `Overview` (including unlinked onboarding state), `Accounts`, `Snapshots & Reports`, `Match Tracking`, and `Lookup & Play` (clickable slash command mentions), enforcing guild-only visibility rules on server channel/thread actions and custom ID length limits. Verify via unit tests in `tests/GitcgNetCord.MainApp.Tests/UserDashboardBuilderTests.cs`.

## 3. NetCord `/dashboard` Module, Slash Command & Component Interactions

- [x] 3.1 Implement `DashboardSlashCommand` (`/dashboard` in Guild, BotDMChannel, and DMChannel contexts) and `DashboardModule`, registering the module in `Extensions.AddDiscordBotModules()`. Verify `dotnet build GitcgNetCord.slnx --no-restore` compiles cleanly.
- [x] 3.2 Implement `DashboardComponentInteraction` handlers for view navigation (`StringMenu`), active-account switching, daily snapshot & match-tracking toggles, save-snapshot modal, delete-snapshot selector, and DM/guild-channel/thread subscription actions with strict `DiscordUserId` ownership, channel-approval, and thread-owner/subscriber permission checks, plus DM-blocked (`403`) handling. Verify via unit tests in `tests/GitcgNetCord.MainApp.Tests/DashboardInteractionsTests.cs`.
- [x] 3.3 Implement ephemeral follow-up triggers (`Card Stats`, `Match Stats`, `Match History`, `Recent Replays`, optional quick `Deck Decode` modal) and the guild-only `Share to Channel` button with deterministic SkiaSharp stream disposal (`await using`) and `RestException` permission-error handling. Verify all SkiaSharp image streams dispose properly and unit tests cover follow-up and DM/guild share-button behavior.

## 4. Verification & Documentation

- [x] 4.1 Run `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` (via `run-tests`) and confirm all existing and new `/dashboard` unit tests pass.
- [x] 4.2 Update player-facing documentation in `docs/wiki/` (`Getting-Started.md`, `Getting-Started-vi.md`, and `_Sidebar.md` if applicable) to introduce `/dashboard` as the primary entry point. Verify links and command descriptions match the implemented `/dashboard` behavior.

## 5. Match Tracking Channel & Community Suggestions

- [x] 5.1 Extend `UserDashboardState` and `UserDashboardService` to load `SuggestedCommunityGuilds` (from `DiscordGuildConfigs` with valid HTTP/HTTPS `InviteUrl` and at least one approved match-tracking or daily-report channel, excluding the current guild) when in DM or an unconfigured guild, using `AsNoTracking()` EF Core queries. Verify via unit tests in `tests/GitcgNetCord.MainApp.Tests/UserDashboardServiceTests.cs`.
- [x] 5.2 Update `UserDashboardComponentBuilder.BuildMatchTrackingView` (and `DashboardCommandMentions`/metadata helpers if needed) to display approved direct channel suggestions, render the `dash-trk-ch-pick` `StringMenu` (disabled when `IsMatchTrackingEnabled` is false, showing `#channel-name` from guild cache when available and subscription status), note thread subscription availability for approved report parent channels, and include community server invite `LinkButtonProperties` when in DM or an unconfigured guild. Verify via unit tests in `tests/GitcgNetCord.MainApp.Tests/UserDashboardBuilderTests.cs`.
- [x] 5.3 Implement `DashboardComponentInteraction` handler and `DashboardModule` registration for `dash-trk-ch-pick` enforcing active-account ownership, `IsMatchTrackingEnabled`, and `IsApprovedMatchChannelAsync` (stale-channel guard), toggling channel subscribe/unsubscribe and refreshing the `Match Tracking` view in place. Verify via unit tests in `tests/GitcgNetCord.MainApp.Tests/DashboardInteractionsTests.cs`.
- [x] 5.4 Run `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` (via `run-tests`) and update `docs/wiki/` if needed to confirm all existing and new tests pass.
