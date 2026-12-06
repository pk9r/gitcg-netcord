# Proposal

## Why

Following `v2.1.0` (`0dbb100`, `7943a91`, `9a802fe`) and the earlier `v2.0.0` `/server` administration unification, `docs/wiki/` no longer reflects the full feature set of **Fischl TCG Bot** (`gitcg-netcord`). Specifically, the new periodic match tracking system (`/tcg-track`) is completely undocumented in the player wiki, the Server Administration guide (`/server ...`) is still marked `*(planned)*` in `Home`, `Home-vi`, and `_Sidebar.md`, `Self-Hosting-and-Deployment.md` omits `MatchTracking__*` configuration variables, and parameter naming across existing player pages mixes `camelCase` and `snake_case`.

## What Changes

- **Add bilingual TCG Match Tracking guide** (`docs/wiki/TCG-Match-Tracking.md` and `docs/wiki/TCG-Match-Tracking-vi.md`):
  - Document `/tcg-track enable|disable`, silent baseline seeding on activation, default 5-minute polling interval, and automatic DM fallback subscription.
  - Document `/tcg-track subscribe|unsubscribe|destinations` across Direct Messages and approved server threads (including thread owner / existing subscriber restrictions).
  - Explain `MatchType` whitelist filtering (`Matching Mode`, `Arena of Champions`, `Teammate Invitation` by default), non-whitelisted notification-only delivery, and interactive **Exclude from Stats** / **Restore to Stats** buttons on whitelisted notifications.
  - Document `/tcg-track stats` (`match_type`, `days`, `account`) and `/tcg-track history` (`limit` 1–25, `match_type`, `included_only`, `account`), plus account removal cleanup behavior (stops tracking and disables destinations while preserving tracked match history).
- **Add bilingual Server Administration guide** (`docs/wiki/Server-Administration.md` and `docs/wiki/Server-Administration-vi.md`):
  - Document `ManageGuild` / `Administrator` guild-only commands: `/server overview show`, `/server invite set|view|remove` (including Suggested Report Servers integration), `/server cardcode add|remove|list` (3 supported image styles: `img-game-background`, `img-simplest`, `img-genshincards`, excluding unimplemented `text`), and `/server report-channel add|remove|list` (approved parent channels shared by `/card-snapshot report` and `/tcg-track`).
- **Update existing wiki navigation & cross-references**:
  - Update `_Sidebar.md`, `Home.md`, and `Home-vi.md` to link `TCG-Match-Tracking` and `Server-Administration` (removing the `*(planned)*` placeholder).
  - Update `Getting-Started.md` / `Getting-Started-vi.md` to include `/tcg-track` in context availability tables (Server / Thread / DM) and HoYoLAB-linked command tables.
  - Update `HoYoLAB-Account-Management.md` / `HoYoLAB-Account-Management-vi.md` to clarify that `/hoyolab remove` also stops `/tcg-track` polling and disables match notification destinations while preserving historical tracked match records, and add cross-links to `TCG-Match-Tracking`.
  - Normalize slash command option names in `Deck-and-Card-Lookup.md` / `-vi.md` and `Card-Stats-and-Reports.md` / `-vi.md` to consistent Discord `snake_case` option names (`sharing_code`, `validation_rule`, `card_id`, `min_use_count`, `top_win_rate_count`, `top_use_count`).
- **Update Self-Hosting configuration reference** (`docs/wiki/Self-Hosting-and-Deployment.md`):
  - Add optional `MatchTracking__PollingIntervalMinutes`, `MatchTracking__AccountThrottleMs`, and `MatchTracking__WhitelistedMatchTypes__*` environment variables under Optional Configuration, and refresh the upgrade tag example from `release-v2.0.0` to `release-v2.1.0`.

## Capabilities

### New Capabilities
<!-- None: pure documentation update (`skip_specs: true` in `.openspec.yaml`). -->

### Modified Capabilities
<!-- None: no runtime behavior, Discord command contracts, or database schemas are modified. -->

## Impact

- **Documentation (`docs/wiki/`)**: Adds 4 new Markdown files (`TCG-Match-Tracking.md`, `TCG-Match-Tracking-vi.md`, `Server-Administration.md`, `Server-Administration-vi.md`) and updates 12 existing Markdown files (`_Sidebar.md`, `Home.md`, `Home-vi.md`, `Getting-Started.md`, `Getting-Started-vi.md`, `HoYoLAB-Account-Management.md`, `HoYoLAB-Account-Management-vi.md`, `Deck-and-Card-Lookup.md`, `Deck-and-Card-Lookup-vi.md`, `Card-Stats-and-Reports.md`, `Card-Stats-and-Reports-vi.md`, and `Self-Hosting-and-Deployment.md`).
- **CI/CD & Wiki Sync**: No workflow changes needed; existing `.github/workflows/sync-wiki.yml` automatically syncs `docs/wiki/**` on push to `main`.
- **Infrastructure Requirements**: No new databases, caches, secrets, or Aspire AppHost resources are required.
