# Proposal

## Why

Players currently have to remember and navigate over 20 fragmented slash commands across `/hoyolab`, `/card`, `/card-snapshot`, `/tcg`, `/tcg-track`, `/deck`, `/tcg-card`, and `/duel` just to see their current bot setup or switch between features. Introducing a single `/dashboard` interactive hub gives users an immediate consolidated overview of their linked account status, snapshot/report settings, and match-tracking state while letting them manage common actions and launch feature views from one place.

## What Changes

- Add a new `/dashboard` slash command (available in guilds, bot DMs, and user DMs) that renders an ephemeral Discord **Components V2** interactive hub (`ComponentContainerProperties`) backed by database state without eagerly calling HoYoLAB APIs on open.
- Organize `/dashboard` into five switchable views via a `StringMenu` navigation bar:
  - **Overview** (default): Active HoYoLAB account summary (or onboarding CTA when no account is linked), daily snapshot & report destination status, match-tracking status & tracked match count, and quick-action buttons.
  - **Accounts**: Linked account list, one-click active account switcher (`StringMenu`), and buttons for adding an account, updating credentials/active UID, or removing an account (reusing existing modal and confirmation flows).
  - **Snapshots & Reports**: Daily snapshot toggle, recent custom/version snapshot summary, save custom snapshot modal, delete custom snapshot selector, and daily report destination management (DM or guild-approved report threads).
  - **Match Tracking**: Tracking enable/disable toggle, active notification destinations summary, context-aware subscribe/unsubscribe actions (DM, approved guild channels, or approved threads), a suggested approved direct-channel picker (`StringMenu`, disabled until tracking is enabled) with thread hints for approved report parent channels, community server invite suggestions when in DM or unconfigured guilds, and triggers for tracked stats and recent match history.
  - **Lookup & Play**: Clickable slash command mentions (`</deck:id>`, `</tcg-card:id>`, `</duel:id>`, `</tcg:id>`) to preserve Discord autocomplete and user-picker UX, plus an optional quick deck-code modal shortcut.
- Deliver heavy/on-demand outputs triggered from the dashboard (`Card Stats`, `Match Stats`, `Match History`, `Live Replays`) as ephemeral follow-up messages so the dashboard message remains intact above, with a `Share to Channel` button when invoked inside a guild.
- Refactor shared business/presentation helpers out of existing command handlers so `/dashboard` and existing slash commands share the same execution paths without duplicating logic. Keep all existing slash commands working unchanged in parallel.

## Capabilities

### New Capabilities
- `user-dashboard`: Provides a unified `/dashboard` ephemeral Components V2 interactive hub aggregating a user's HoYoLAB account, daily snapshot/report, and match-tracking status with multi-view navigation, quick actions, and follow-up feature launches.

### Modified Capabilities
<!-- No existing spec requirements are modified; all existing slash commands remain backward-compatible. -->

## Impact

- **New infrastructure requirements**: None. No new databases, caches, Aspire AppHost resources, or EF Core schema migrations are required; `/dashboard` reads and updates existing PostgreSQL entities (`HoyolabAccount`, `ActiveHoyolabAccount`, `CardSnapshot`, `DiscordDailyReportThread`, `MatchTrackingDestination`, `TrackedMatch`) and reuses existing HoYoLAB HTTP services and SkiaSharp rendering pipelines.
- **Affected code**:
  - `src/GitcgNetCord.MainApp/Modules/Feats/` (new `DashboardModule` registration in `Extensions.AddDiscordBotModules()`).
  - `src/GitcgNetCord.MainApp/Commands/Slash/` & `Commands/Interactions/` (new `DashboardSlashCommand`, `DashboardComponentInteraction`, and extracted shared helpers/services from `HoyolabAccountsSlashCommand`, `CardSlashCommand`, `CardSnapshotSlashCommand`, `TcgSlashCommand`, and `TcgTrackSlashCommand`).
  - `tests/GitcgNetCord.MainApp.Tests/` (unit tests covering dashboard state aggregation, Components V2 rendering, permission/ownership checks, and shared helper behavior).
