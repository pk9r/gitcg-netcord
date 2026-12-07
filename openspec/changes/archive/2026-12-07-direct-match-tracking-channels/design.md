# Design

## Context

See [proposal.md](proposal.md) for motivation and scope.

Currently, `MatchTrackingDestination` persists `DestinationId` (`ulong`), `GuildId` (`ulong`, `0` for DM), `DiscordUserId`, `HoyolabAccountId`, and `IsEnabled`, with a unique index on `(DestinationId, HoyolabAccountId)`. Delivery in `MatchNotificationDeliveryService` already sends directly via `RestClient.SendMessageAsync(destination.DestinationId, message)` regardless of whether `DestinationId` is a DM, thread, or text channel, and `TcgTrackToggleComponentInteraction` already authorizes toggle clicks by `match.DiscordUserId`.

However, `TcgTrackSlashCommand.SubscribeAsync` and `UnsubscribeAsync` only inspect `context.Channel` and accept `DMChannel` or `GuildThread` (under `DiscordDailyReportChannels`), rejecting guild text channels. Additionally, `ServerModule` has no admin configuration for direct match-tracking channels, and `MatchTrackingDestination` does not record whether a guild destination is a thread or a direct channel.

## Goals / Non-Goals

**Goals:**
- Separate server-level direct match-tracking channels (`DiscordMatchTrackingChannels`) from daily-report thread parent channels (`DiscordDailyReportChannels`).
- Keep `GitcgNetCord.Core` responsible for entities, EF Core configuration, destination repository methods, and REST delivery; keep `GitcgNetCord.MainApp` responsible for NetCord slash commands, module registration, and EF Core migrations.
- Support optional `channel` targeting on `/tcg-track subscribe` and `/tcg-track unsubscribe` so users can manage subscriptions even when a shared feed channel restricts member messages.
- Deactivate active channel subscriptions immediately when an administrator removes an approved match-tracking channel.
- Keep `GitcgNetCord.MatchTracker` polling/delivery loop unchanged while accurately logging destination types.

**Non-Goals:**
- Changing daily report thread subscription rules (`/card-snapshot report` and `DiscordDailyReportChannels` remain thread-parent based).
- Allowing administrators to subscribe or unsubscribe another user's HoYoLAB account on their behalf.
- Adding new Redis caches, external services, or Aspire AppHost / ServiceDefaults resources (existing PostgreSQL and Redis wiring suffices).

## Decisions

### 1. Dedicated `DiscordMatchTrackingChannel` entity vs. reusing `DiscordDailyReportChannel`
- **Decision:** Introduce a separate `DiscordMatchTrackingChannel` entity (`Id` with `ValueGeneratedNever()`, `GuildId`, `CreatedAt`) and `DbSet<DiscordMatchTrackingChannel>` in `AppDbContext`, managed via `/server match-channel add|remove|list`.
- **Rationale:** `DiscordDailyReportChannels` defines parent channels where personal threads (including forum threads) are created. Reusing it for direct match-tracking feeds would allow raw match notifications to be posted into thread-only parent channels or fail on Forum channels. A dedicated table keeps admin intent explicit and isolated.
- **Alternative considered:** Adding a boolean mode flag on `DiscordDailyReportChannels`. Rejected because thread-parent channels and feed channels have distinct channel-type constraints (Forum channels are valid parents for threads, invalid for direct messages) and distinct admin commands.

### 2. Explicit `MatchTrackingDestinationType` on `MatchTrackingDestination`
- **Decision:** Add `MatchTrackingDestinationType` (`DirectMessage`, `Thread`, `Channel`) persisted as a string column (`DestinationType`) on `MatchTrackingDestinations`, backfilled in the EF Core migration (`CASE WHEN "GuildId" = 0 THEN 'DirectMessage' ELSE 'Thread' END`).
- **Rationale:** Distinguishes direct channels from threads in `/tcg-track destinations` and delivery warning logs without extra Discord REST lookups or cross-table joins.
- **Compatibility guard:** Formatting and logging helpers treat `GuildId == 0` as DM and `DestinationType == Channel` as Server Channel (defaulting any non-zero `GuildId` without `Channel` to Thread) so existing in-memory unit tests remain compatible.
- **Alternative considered:** Inferring channel vs. thread from `GatewayClient` cache or joining `DiscordMatchTrackingChannels`. Rejected because `GitcgNetCord.MatchTracker` has no `GatewayClient` cache, and removing a channel from `DiscordMatchTrackingChannels` would break inference for disabled historical rows.

### 3. NetCord channel-type validation (`TextGuildChannel` vs `GuildThread`)
- **Decision:**
  - On `/server match-channel add` and `/server match-channel remove`, annotate `Channel? channel = null` with `AllowedChannelTypes = [ChannelType.TextGuildChannel, ChannelType.AnnouncementGuildChannel]`.
  - In `NetCord`, `GuildThread` inherits from `TextGuildChannel`, so runtime validation MUST check `targetChannel is TextGuildChannel and not GuildThread` (alongside `(targetChannel as IGuildChannel)?.GuildId == guildId`) to reject threads, forums, categories, and voice channels when `channel` is omitted inside a thread or non-text channel.
  - On `/tcg-track subscribe` and `/tcg-track unsubscribe`, annotate `Channel? channel = null` with `AllowedChannelTypes = [ChannelType.TextGuildChannel, ChannelType.AnnouncementGuildChannel, ChannelType.PublicGuildThread, ChannelType.PrivateGuildThread, ChannelType.AnnouncementGuildThread]` and resolve `targetChannel = channel ?? context.Channel`.
- **Rationale:** Lets users subscribe from another channel (e.g., `#bot-commands`) when `#match-feed` disables member posting, while keeping thread permission rules intact when targeting a `GuildThread`.

### 4. Immediate deactivation on `/server match-channel remove`
- **Decision:** Removing a channel via `MatchTrackingDestinationService.RemoveMatchChannelAsync(ulong channelId, ulong guildId)` deletes the `DiscordMatchTrackingChannel` row and bulk-updates (`ExecuteUpdateAsync` or tracked entities for InMemory test compatibility) matching `MatchTrackingDestinations` (`DestinationId == channelId && GuildId == guildId && IsEnabled`) to `IsEnabled = false` with `UpdatedAt = DateTimeOffset.UtcNow`.
- **Rationale:** Stops notifications immediately when an admin revokes a channel rather than waiting for a Discord 403/404 error. Disabling rather than deleting rows preserves historical subscription metadata consistently with inaccessible-destination handling.
- **Implementation note:** Updating tracked entities (rather than `ExecuteUpdateAsync` alone) ensures unit tests using EF Core InMemory provider behave identically to PostgreSQL; the result set per channel is small and bounded.

### 5. Migration Policy
- **Decision:** Generate and apply schema changes exclusively through `dotnet ef migrations add` and `dotnet ef database update` targeting `src/GitcgNetCord.MainApp` (`--project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`). Application startup (`Program.cs` and background workers) MUST NOT execute runtime migrations.

## Risks / Trade-offs

- **[Risk] Bot lacks `SendMessages` / `ViewChannel` permission in an approved match-tracking channel** -> Mitigation: `MatchNotificationDeliveryService` already catches `RestException` (`403 Forbidden` / `404 NotFound`) and disables the destination; admin validation ensures only text/announcement channels are registered, and the confirmation message can remind admins to ensure bot posting permissions.
- **[Risk] Cross-guild channel ID spoofing** -> Mitigation: Command handlers explicitly verify `(targetChannel as IGuildChannel)?.GuildId == context.Interaction.GuildId` and query `DiscordMatchTrackingChannels` filtered by both `Id` and `GuildId`.
- **[Risk] High notification volume in a shared channel** -> Mitigation: Already mitigated at the domain layer by `MatchTrackingDestination` per-account uniqueness and `TcgTrackToggleComponentInteraction` ownership checks (`match.DiscordUserId == context.User.Id`) so other users cannot tamper with someone else's match stats.

## Migration Plan

1. Add `DiscordMatchTrackingChannel`, `MatchTrackingDestinationType`, `MatchTrackingDestination.DestinationType`, and `AppDbContext` model configuration in `GitcgNetCord.Core`.
2. Generate EF Core migration via `dotnet ef migrations add AddDirectMatchTrackingChannels --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`, including SQL backfill of `DestinationType` for existing `MatchTrackingDestinations` rows (`DirectMessage` when `GuildId = 0`, otherwise `Thread`).
3. Apply migration to local database via `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp` before running integrated services.
4. Deploy updated `GitcgNetCord.MainApp` and `GitcgNetCord.MatchTracker` after migration completes. Rollback requires disabling/removing direct channel destinations and reverting the migration (`dotnet ef database update <previous-migration>`).
