# Tasks

## 1. New Bilingual Wiki Guides

- [x] 1.1 Create `docs/wiki/TCG-Match-Tracking.md` and `docs/wiki/TCG-Match-Tracking-vi.md` with top language switchers, `/tcg-track enable|disable` (baseline seeding, 5-minute polling, auto DM fallback), `/tcg-track subscribe|unsubscribe|destinations` (DM and approved thread permissions), `MatchType` whitelist vs. notification-only modes, interactive **Exclude from Stats** / **Restore to Stats** buttons, `/tcg-track stats` and `/tcg-track history` (`snake_case` options), and account-removal preservation behavior; verify all command names, defaults, and links against `TcgTrackSlashCommand.cs`, `MatchTrackingOptions.cs`, and `MatchNotificationDeliveryService.cs`.
- [x] 1.2 Create `docs/wiki/Server-Administration.md` and `docs/wiki/Server-Administration-vi.md` with top language switchers, `ManageGuild`/`Administrator` guild-only prerequisites, `/server overview show`, `/server invite set|view|remove`, `/server cardcode add|remove|list` (`img-game-background`, `img-simplest`, `img-genshincards` only), and `/server report-channel add|remove|list` (shared by `/card-snapshot report` and `/tcg-track`); verify all subcommands, option names, and permissions against `ServerModule.cs`, `ServerSlashCommand.cs`, `CardCodeChannelSlashCommand.cs`, and `CardSnapshotSlashCommand.cs`.

## 2. Navigation & Existing Player Wiki Updates

- [x] 2.1 Update `docs/wiki/_Sidebar.md`, `docs/wiki/Home.md`, and `docs/wiki/Home-vi.md` to add `TCG-Match-Tracking` / `TCG-Match-Tracking-vi` under Player Guide, promote `Server-Administration` / `Server-Administration-vi` out of `*(planned)*`, and remove the obsolete Upcoming Documentation placeholder; verify every sidebar and index slug matches an existing file in `docs/wiki/`.
- [x] 2.2 Update `docs/wiki/Getting-Started.md`, `docs/wiki/Getting-Started-vi.md`, `docs/wiki/HoYoLAB-Account-Management.md`, and `docs/wiki/HoYoLAB-Account-Management-vi.md` to include `/tcg-track` in context and account-required tables, document that `/hoyolab remove` stops match tracking and disables match notification destinations while preserving tracked match history, and link to `TCG-Match-Tracking`; verify cross-links and `snake_case` option names (`sharing_code`).
- [x] 2.3 Update `docs/wiki/Deck-and-Card-Lookup.md`, `docs/wiki/Deck-and-Card-Lookup-vi.md`, `docs/wiki/Card-Stats-and-Reports.md`, and `docs/wiki/Card-Stats-and-Reports-vi.md` to standardize parameter tables and examples to `snake_case` (`sharing_code`, `validation_rule`, `card_id`, `min_use_count`, `top_win_rate_count`, `top_use_count`) and add cross-links to `Server-Administration` and `TCG-Match-Tracking` where relevant; verify option consistency across syntax blocks and tables.

## 3. Self-Hosting Guide Update & Wiki Integrity Verification

- [x] 3.1 Update `docs/wiki/Self-Hosting-and-Deployment.md` to document optional `MatchTracking__PollingIntervalMinutes` (default `5`), `MatchTracking__AccountThrottleMs` (default `1500`), and `MatchTracking__WhitelistedMatchTypes__*` environment variables under Optional Configuration, and update the upgrade tag example from `release-v2.0.0` to `release-v2.1.0`; verify keys and defaults match `MatchTrackingOptions.cs`.
- [x] 3.2 Audit all internal wiki links (`[label](Slug)`), language-switcher headers, and `git status` across `docs/wiki/` to confirm zero broken slugs, zero unintended edits outside `docs/wiki/`, and passing `dotnet test GitcgNetCord.slnx --configuration Release --no-build` (or confirm no code/project files were touched).

## Workflow follow-up

- Archive the change with `/openspec-archive-change` after review requirements are satisfied.
