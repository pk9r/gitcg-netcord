# Proposal

## Why

Currently, server-based TCG match tracking requires users to create or enter a Discord Thread under an approved daily report parent channel before running `/tcg-track subscribe`. Server administrators who want a dedicated shared feed channel for match notifications (for example, `#match-feed`) cannot designate a regular text channel for direct match-tracking subscriptions, forcing unnecessary thread management overhead.

## What Changes

- Add administrator commands `/server match-channel add`, `/server match-channel remove`, and `/server match-channel list` (requiring `ManageGuild` or `Administrator` in a guild context) to manage approved text-capable guild channels where users can subscribe directly to match notifications without creating a thread.
- Automatically disable (`IsEnabled = false`) active `MatchTrackingDestination` subscriptions targeting a channel when an administrator removes that channel via `/server match-channel remove`, stopping further deliveries immediately.
- Update `/server overview show` to display registered direct match-tracking channels alongside card code and daily report channels, plus quick admin command hints.
- Extend `/tcg-track subscribe` and `/tcg-track unsubscribe` with an optional `channel` parameter (defaulting to the current channel) so users can subscribe or unsubscribe their own HoYoLAB accounts either inside an approved match-tracking channel or from another channel in the same server (supporting feed channels where member chat is restricted), while preserving existing DM and approved thread workflows.
- Differentiate destination kinds (DM, server thread, direct server channel) on `MatchTrackingDestination` so `/tcg-track destinations`, `/tcg-track enable` notices, and delivery logs accurately distinguish direct channels from threads.
- **Infrastructure:** Add a PostgreSQL table for approved direct match-tracking channels and a destination-kind column on `MatchTrackingDestinations` via EF Core CLI migrations (`dotnet ef`). No new Redis caches, external services, or Aspire AppHost resources are required.

## Capabilities

### New Capabilities

<!-- None: this change extends existing match-tracking and server-configuration capabilities. -->

### Modified Capabilities

- `tcg-match-tracking`: Add admin management of approved direct match-tracking channels (`/server match-channel add|remove|list`) with subscription deactivation on channel removal, support optional `channel` targeting on `/tcg-track subscribe` and `/tcg-track unsubscribe` for approved guild channels (as well as threads and DMs), and distinguish direct server channels from threads in `/tcg-track destinations` and `/tcg-track enable` guidance.
- `server-configuration`: Update `/server overview show` to include registered direct match-tracking channels and quick-command hints.
- `match-tracking-service`: Clarify direct REST delivery and inaccessible-destination cleanup requirements to cover approved direct guild channels in addition to DMs and approved guild threads.

## Impact

- **Core entities, DbContext & services (`src/GitcgNetCord.Core`)**: New `DiscordMatchTrackingChannel` entity, `MatchTrackingDestination` destination-type discrimination, `AppDbContext` configuration, and `MatchTrackingDestinationService` / `MatchNotificationDeliveryService` updates.
- **EF Core migrations (`src/GitcgNetCord.MainApp/Migrations`)**: New migration generated and applied via `dotnet ef`.
- **Discord bot modules & commands (`src/GitcgNetCord.MainApp`)**: Updates to `ServerModule`, `ServerSlashCommand`, `HoyolabGcgModule`, and `TcgTrackSlashCommand` (keeping all Discord UI text in English).
- **Standalone MatchTracker (`src/GitcgNetCord.MatchTracker`)**: Continues polling and delivering via shared `MatchTrackingDestination` records without polling-loop changes.
- **Tests (`tests/GitcgNetCord.MainApp.Tests`)**: Unit tests covering channel registration/removal cleanup, `channel` parameter validation, and subscription/unsubscription authorization rules.
