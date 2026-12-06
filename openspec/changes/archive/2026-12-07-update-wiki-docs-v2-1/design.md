# Design

## Context

See `proposal.md` for motivation and scope. Existing wiki conventions and codebase facts governing this documentation update:

- **Flat GitHub Wiki layout (`docs/wiki/`)**: Established in `2026-11-30-add-bilingual-user-wiki`, all pages live directly under `docs/wiki/` using hyphenated filenames (`Page-Name.md` for English, `Page-Name-vi.md` for Vietnamese) with a shared `_Sidebar.md` and a top language-switcher bar (`> 🌐 **English** | [Tiếng Việt](Page-Name-vi)` / `> 🌐 [English](Page-Name) | **Tiếng Việt**`).
- **Auto-sync workflow**: `.github/workflows/sync-wiki.yml` mirrors `docs/wiki/` via `rsync -a --delete` to `gitcg-netcord.wiki.git` on `main` pushes.
- **Verified `/tcg-track` behavior (`HoyolabGcgModule.cs`, `TcgTrackSlashCommand.cs`, `MatchTrackingOptions.cs`, `MatchTrackingProcessor.cs`, `MatchNotificationDeliveryService.cs`, `TcgTrackToggleComponentInteraction.cs`)**:
  - `PollingIntervalMinutes` defaults to `5` (range `1..1440`), `AccountThrottleMs` defaults to `1500` (range `0..60000`), and `WhitelistedMatchTypes` defaults to `["Matching Mode", "Arena of Champions", "Teammate Invitation"]`.
  - `/tcg-track enable` silently seeds current recent matches as a baseline and auto-subscribes the caller's DM channel if no active destinations exist (warning cleanly if Discord DMs are blocked).
  - `/tcg-track subscribe` / `unsubscribe` work in DMs or inside a Guild Thread whose parent channel is registered via `/server report-channel add` (restricted to thread owner or an existing match-tracking subscriber in that thread).
  - Whitelisted modes count toward statistics and include an interactive **Exclude from Stats** / **Restore to Stats** toggle button; non-whitelisted modes still send notifications without counting toward statistics.
  - `/tcg-track stats` accepts `match_type`, `days` (> 0), and `account`; `/tcg-track history` accepts `limit` (1–25, default 10), `match_type`, `included_only` (default false), and `account`.
- **Verified `/server` behavior (`ServerModule.cs`, `ServerSlashCommand.cs`, `CardCodeChannelSlashCommand.cs`, `CardSnapshotSlashCommand.cs`, `SharingDecodeType.cs`)**:
  - Guild-only (`InteractionContextType.Guild`) and requires `Permissions.ManageGuild` or `Permissions.Administrator`.
  - Subcommands: `/server overview show`, `/server invite set|view|remove`, `/server cardcode add|remove|list` (supports `img-game-background`, `img-simplest`, `img-genshincards`; `text` is unimplemented for rendering), `/server report-channel add|remove|list`.
- **NetCord Discord option naming**: NetCord converts C# camelCase parameters (`sharingCode`, `validationRule`, `cardId`, `minUseCount`, `topWinRateCount`, `topUseCount`, `matchType`, `includedOnly`) to lowercase `snake_case` in Discord slash command UIs.

## Goals / Non-Goals

**Goals:**
- Keep `TCG-Match-Tracking` separate from `Card-Stats-and-Reports` so players clearly distinguish real-time match-level tracking (`/tcg-track`, 5-minute polling, per-match toggle) from 04:00 AM daily aggregate deltas (`/card` & `/card-snapshot`).
- Promote `Server-Administration` from a `*(planned)*` placeholder to full bilingual EN/VI documentation covering all `/server` subcommands.
- Standardize slash command option names across all player and admin pages to `snake_case` matching Discord's UI.
- Document `MatchTracking__*` runtime options in `Self-Hosting-and-Deployment.md` while keeping self-hosting pages English-only.

**Non-Goals:**
- Translating `Database-and-Redis-Setup.md` or `Self-Hosting-and-Deployment.md` into Vietnamese.
- Documenting hidden/incomplete features (`/duel`, `/update-emojis` dev-only command, or unimplemented `text` deck decode mode).
- Modifying any C# source files, EF Core migrations, Aspire AppHost, or GitHub Actions workflows.

## Decisions

### Decision 1: Separate `TCG-Match-Tracking` Page Pair Instead of Merging into `Card-Stats-and-Reports`
- **Choice**: Create `docs/wiki/TCG-Match-Tracking.md` and `docs/wiki/TCG-Match-Tracking-vi.md` as standalone bilingual pages, with cross-links to `Card-Stats-and-Reports`, `HoYoLAB-Account-Management`, and `Server-Administration`.
- **Rationale**: `Card-Stats-and-Reports.md` is already ~107 lines covering `/card`, `/card-snapshot save|list|daily|delete`, and `/card-snapshot report`. Adding `/tcg-track`'s 7 subcommands, whitelist semantics, and interactive button lifecycle would bloat the page and blur two fundamentally different tracking models (04:00 AM card proficiency deltas vs. 5-minute match-list polling).
- **Alternative Considered**: Appending a `/tcg-track` section to `Card-Stats-and-Reports.md` (rejected due to page length and conceptual overlap confusion).

### Decision 2: Bilingual `Server-Administration` Page Pair (`Server-Administration.md` / `-vi.md`)
- **Choice**: Create `docs/wiki/Server-Administration.md` and `docs/wiki/Server-Administration-vi.md` and replace the `*(planned)*` placeholder in `_Sidebar.md`, `Home.md`, and `Home-vi.md`.
- **Rationale**: Server moderators running community Genshin Impact TCG Discord servers in both English and Vietnamese communities use `/server cardcode`, `/server report-channel`, and `/server invite` directly inside Discord, matching the bilingual audience of the Player Guide. Note clearly that `/server report-channel` approves parent channels for both `/card-snapshot report` and `/tcg-track` threads.
- **Alternative Considered**: English-only `Server-Administration.md` (rejected because Vietnamese community server admins were already promised a bilingual entry in `Home-vi.md`).

### Decision 3: Standardize Discord Option Names to `snake_case`
- **Choice**: Align both syntax blocks and parameter tables across `Deck-and-Card-Lookup`, `Card-Stats-and-Reports`, `TCG-Match-Tracking`, and `Getting-Started` to `snake_case` (`sharing_code`, `validation_rule`, `card_id`, `min_use_count`, `top_win_rate_count`, `top_use_count`, `match_type`, `included_only`).
- **Rationale**: Eliminates existing inconsistencies within `Deck-and-Card-Lookup.md` and `Card-Stats-and-Reports.md` where syntax snippets used `snake_case` while parameter tables used `camelCase`, and matches exact option names rendered by Discord clients via NetCord.
- **Alternative Considered**: Keeping `camelCase` everywhere (rejected because Discord slash command options reject uppercase characters).

## Risks / Trade-offs

- **[Risk: Broken internal wiki links or language-switcher slugs after renaming/adding pages]** → Mitigation: Verify every `[Title](Slug)` link in `_Sidebar.md`, `Home.md`, `Home-vi.md`, and all new/updated pages matches exact flat filenames without `.md` extensions or broken anchors.
- **[Risk: Self-hosting environment variable names drifting from `MatchTrackingOptions.cs`]** → Mitigation: Cross-check every `MatchTracking__*` key against `MatchTrackingOptions.ConfigurationSectionName` (`"MatchTracking"`) and property names in `MatchTrackingOptions.cs` before finalizing `Self-Hosting-and-Deployment.md`.
