# Design

## Context

See `proposal.md` for motivation and scope. Currently, `GitcgNetCord.MainApp` organizes user features across separate slash command modules (`HoyolabAccountModule`, `HoyolabGcgModule`, `CardSnapshotModule`, `CardCodeModule`, `DuelModule`), with command handlers (`*SlashCommand`) tightly coupling business logic, HoYoLAB/database queries, and `ApplicationCommandContext` responses. Meanwhile, `ServerSlashCommand.OverviewShowAsync` already demonstrates the value of a single-command summary view for guild administrators, and `CardSlashCommand` / `SelectDecksComponentInteraction` already establish the project's **NetCord Components V2** pattern (`MessageFlags.IsComponentsV2`, `ComponentContainerProperties`, `TextDisplayProperties`, `MediaGalleryProperties`).

## Goals / Non-Goals

**Goals:**
- Provide a single `/dashboard` ephemeral Components V2 hub backed by fast, read-only database aggregation on open.
- Separate architectural layers cleanly:
  - **Domain / Data Aggregation**: A `UserDashboardService` (or query service) reading user account, snapshot, report-thread, and match-tracking state with `AsNoTracking()` queries.
  - **Shared Feature Execution & Rendering Helpers**: Extract reusable logic from existing `*SlashCommand` classes so slash commands and `/dashboard` interactions invoke the same execution and embed/image builders without duplicating code.
  - **NetCord Command & Interaction Layer**: `DashboardModule`, `DashboardSlashCommand`, and `DashboardComponentInteraction` handling navigation, modal submissions, toggles, follow-up responses, and guild public-sharing actions.
- Keep all SkiaSharp native image streams deterministically disposed (`await using var imageStream`) whenever `/dashboard` triggers Card Stats or Deck decoding rendering.
- Require zero database schema migrations and zero Aspire AppHost changes.

**Non-Goals:**
- Replacing or removing existing slash commands (`/hoyolab`, `/card`, `/card-snapshot`, `/tcg-track`, `/tcg`, `/deck`, `/tcg-card`, `/duel`).
- Re-implementing Discord autocomplete inside Discord Modals for `/tcg-card` or `/deck` (Discord does not support autocomplete in modals).
- Calling HoYoLAB HTTP APIs during initial `/dashboard` render or tab switching.

## Decisions

### 1. Components V2 Ephemeral Container with `StringMenu` View Switcher
- **Choice**: Use `MessageFlags.Ephemeral | MessageFlags.IsComponentsV2` with a `ComponentContainerProperties` layout: summary/content `TextDisplayProperties`, `ComponentSeparatorProperties` (where appropriate), direct `StringMenuProperties` selectors (`Overview`, `Accounts`, `Snapshots & Reports`, `Match Tracking`, `Lookup & Play`, plus view-specific pickers such as `dash-trk-ch-pick`), and context-sensitive `ActionRowProperties` buttons (including `LinkButtonProperties` for suggested community server invites).
- **Rationale**: Components V2 avoids the 5-ActionRow/embed-character friction when combining structured status blocks, multiple selectors, and action buttons, and matches the UI style already adopted by `/card` and `/deck`.
- **Alternatives considered**: Classic `EmbedProperties` + `ActionRowProperties` (simpler, used in `/server overview show`), rejected because multi-view navigation + inline selectors + status sections become cramped and less readable on mobile.

### 2. Parameterized CustomId Convention for Dashboard State
- **Choice**: Encode stateless navigation and target IDs in NetCord component custom IDs using kebab-case prefixes and `:` parameter delimiters (e.g., `dash-nav`, `dash-acc-switch`, `dash-snap-toggle:{view}`, `dash-trk-toggle:{view}`, `dash-trk-ch-pick`, `dash-share:{kind}:{accountId:N}`), keeping custom IDs well under Discord's 100-character limit and validating `DiscordUserId == context.User.Id` on every handler.
- **Rationale**: Stateless custom IDs avoid storing per-message UI state in Redis/PostgreSQL and survive bot restarts seamlessly, matching `DailyReportDestinationComponentInteraction` (`drpt-ch:{channelId}:{accountId}`).

### 3. Ephemeral Follow-Ups for Heavy Actions + `Share to Channel`
- **Choice**: View switches and state toggles (`Accounts`, `Snapshots`, `Match Tracking`) update the dashboard message in place (`DeferredModifyMessage`). Heavy or API-calling actions (`Card Stats`, `Match Stats`, `Match History`, `Recent Replays`, `Quick Deck Decode`) send a new ephemeral follow-up (`DeferredMessage(MessageFlags.Ephemeral)`), attaching a `Share to Channel` button when `context.Interaction.GuildId` is present.
- **Rationale**: Keeps the `/dashboard` control surface intact above so the user can inspect stats and continue navigating without re-running `/dashboard`. Ensures SkiaSharp image streams created for `Card Stats` or `Deck` follow-ups are bound to `await using` scopes and disposed right after `ModifyResponseAsync`.
- **Note on `Share to Channel`**: Clicking `Share to Channel` posts the rendered payload publicly in the current channel (re-rendering or forwarding the payload cleanly without exposing tokens). For image outputs (`Card Stats`, `Deck`), re-generating from the existing creator or reusing cached data inside `await using` ensures deterministic SkiaSharp disposal.

### 4. Extracting Shared Helpers Without Breaking Existing Commands
- **Choice**: Factor shared business/presentation helpers out of `HoyolabAccountsSlashCommand`, `CardSlashCommand`, `CardSnapshotSlashCommand`, `TcgSlashCommand`, and `TcgTrackSlashCommand` (e.g., snapshot save/delete core, card-stats execution returning `MessageProperties`/render result, match-tracking enable/disable core, tracked stats/history embed builders), keeping existing slash command method signatures and DI registration intact. Apply `csharp-refactoring` discipline when extracting shared internal methods verified by `InternalsVisibleTo("GitcgNetCord.MainApp.Tests")`.
- **Alternatives considered**: Invoking slash command methods directly or duplicating logic inside `DashboardComponentInteraction` — rejected because `ApplicationCommandContext` is coupled to slash command handlers and duplication violates maintainability.

### 5. Single-Pass Read-Only Aggregation (`UserDashboardService`)
- **Choice**: Introduce `UserDashboardService` in `GitcgNetCord.MainApp` (or `Core`) to load a `UserDashboardState` snapshot for a given `(ulong discordUserId, ulong? guildId, ulong? channelId)` using `AsNoTracking()` EF Core queries (`HoyolabAccounts`, `ActiveHoyolabAccounts`, `CardSnapshots` summary counts/recent list, `DiscordDailyReportThreads`, `MatchTrackingDestinations`, `TrackedMatches` counts, guild-approved `DiscordDailyReportChannels` / `DiscordMatchTrackingChannels` when `guildId` is present, plus `SuggestedCommunityGuilds` from `DiscordGuildConfigs` with valid `InviteUrl` and approved tracking or report channels when in DM or an unconfigured guild). When building `StringMenu` channel options in `UserDashboardComponentBuilder`, resolve optional `#channel-name` and community guild names from `GatewayClient` cache with deterministic fallbacks (`Channel {id}` / `Community Server`).
- **Rationale**: Keeps `/dashboard` latency minimal, avoids N+1 queries, and cleanly isolates data access from NetCord UI rendering.

## Risks / Trade-offs

- **CustomId length / parameter limits**: Encoding multiple IDs in custom IDs could exceed Discord's 100-char limit if unguarded → **Mitigation**: Keep short prefixes (`dash:*`) and pass compact `Guid` (`N` format, 32 chars) or `ulong` IDs, never arbitrary user strings.
- **Context drift on `Share to Channel`**: A user may trigger `Card Stats` in a channel where the bot lacks `SendMessages` or `AttachFiles` → **Mitigation**: Catch `RestException` (`Forbidden`) and reply ephemerally with an actionable English permission notice.
- **Discord `Components V2` flag compatibility**: Discord rejects mixing `Content`/`Embeds` with `MessageFlags.IsComponentsV2` → **Mitigation**: Ensure all `/dashboard` message builders strictly use `ComponentContainerProperties` + `TextDisplayProperties` / `ActionRowProperties` when `IsComponentsV2` is set, and cover builder outputs with xUnit tests.
- **Reused existing modals (`AddHoyolabAccount`, `UpdateActiveHoyolabAccount`)**: Existing modals reply with their own confirmation/onboarding embeds rather than editing the `/dashboard` message → **Mitigation**: Accept existing modal follow-up responses and include a lightweight `Refresh` button on `/dashboard` so users can immediately sync the view after completing a modal.
