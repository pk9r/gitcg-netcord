# Proposal

## Why

The project's [README.md](../../README.md) links to the [GitHub Wiki](https://github.com/pk9r/gitcg-netcord/wiki) as its comprehensive documentation hub, yet `gitcg-netcord.wiki.git` currently contains only the default placeholder `Home.md` and no `_Sidebar.md`. With `v2.0.0` introducing unified `/hoyolab`, `/card-snapshot`, and `/card-snapshot report` workflows alongside deck rendering and card lookup commands, end users need clear, bilingual (English and Vietnamese) documentation maintained as versioned repository files and automatically published to the GitHub Wiki.

## What Changes

- Create a versioned Docs-as-Code source tree under `docs/wiki/` containing bilingual (English + Vietnamese) player documentation:
  - Shared `_Sidebar.md` linking each topic in both languages (`[English](Page-Name) · [VI](Page-Name-vi)`).
  - Five bilingual page pairs (10 Markdown files), each with a top language-switcher bar and text-first examples:
    - `Home.md` / `Home-vi.md`: Bot overview (Fischl TCG Bot), invite/support links, and navigation index (with placeholders reserved for future Server Admin and Self-Hosting guides).
    - `Getting-Started.md` / `Getting-Started-vi.md`: Using the bot in servers vs. Direct Messages, and commands usable immediately vs. commands requiring a linked HoYoLAB account.
    - `Deck-and-Card-Lookup.md` / `Deck-and-Card-Lookup-vi.md`: `/deck` (image renderer styles, validation rules, languages, `account-decks` / `hoyolab-accounts` shortcuts; omitting unimplemented `text` mode), `/tcg-card`, `/ping`, and automatic deck-code detection in configured channels.
    - `HoYoLAB-Account-Management.md` / `HoYoLAB-Account-Management-vi.md`: `/hoyolab add|list|switch|remove`, retrieving `ltuid_v2` and `ltoken_v2`, token privacy/soft-delete retention, and `/tcg` match history lookup.
    - `Card-Stats-and-Reports.md` / `Card-Stats-and-Reports-vi.md`: `/card` periodic/version filtering and thresholds, `/card-snapshot save|list|daily|delete` (04:00 AM server reset capture), and `/card-snapshot report subscribe|unsubscribe|list` (DMs, approved server threads, and server suggestions).
- Exclude `/duel` from user-facing documentation while that feature remains incomplete/hidden.
- Add a GitHub Actions workflow (`.github/workflows/sync-wiki.yml`) to automatically push `docs/wiki/` changes from `main` to `gitcg-netcord.wiki.git` (`master`), with `workflow_dispatch` support for manual runs.

## Capabilities

### New Capabilities
None. This change adds repository documentation (`docs/wiki/`) and GitHub Wiki synchronization tooling (`.github/workflows/sync-wiki.yml`) only; runtime bot behavior, Discord commands, database schemas, and external service contracts remain unchanged (`skip_specs: true`).

### Modified Capabilities
None.

## Impact

- **Documentation (`docs/wiki/`)**: Adds 11 Markdown files (`_Sidebar.md` plus 5 English and 5 Vietnamese pages) using flat filenames compatible with GitHub Wiki URL routing and text-first examples (no binary screenshot assets in Phase 1).
- **CI/CD & Tooling (`.github/workflows/sync-wiki.yml`)**: Adds an automated workflow triggered on `main` pushes modifying `docs/wiki/**` or `.github/workflows/sync-wiki.yml` (plus `workflow_dispatch`) to sync `docs/wiki/` to `https://github.com/pk9r/gitcg-netcord.wiki.git`. Existing `ci.yml` and `docker-release.yml` remain unmodified.
- **Infrastructure Requirements**: No new databases, caches, secrets infrastructure, or Aspire AppHost resources are required (sync uses `GITHUB_TOKEN` with `contents: write` if permitted by repository settings, or an optional PAT fallback documented in `design.md`).
