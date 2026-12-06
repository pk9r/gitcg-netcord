# Tasks

## 1. Wiki Navigation & Bilingual Home

- [x] 1.1 Create `docs/wiki/_Sidebar.md` linking all five bilingual User Guide topics (`Home`, `Getting-Started`, `Deck-and-Card-Lookup`, `HoYoLAB-Account-Management`, `Card-Stats-and-Reports`) using concise `[English](Page-Name) · [VI](Page-Name-vi)` entries plus reserved placeholder notes for future Server Admin and Self-Hosting sections; verify every slug matches the planned flat filenames under `docs/wiki/`.
- [x] 1.2 Create `docs/wiki/Home.md` and `docs/wiki/Home-vi.md` with the top language-switcher bar, Fischl TCG Bot overview, invite and Discord support links matching `README.md`, and a quick navigation table of User Guide pages (explicitly omitting `/duel`); verify both pages are parallel in structure and contain valid internal wiki slugs.

## 2. Player Guide Pages (English & Vietnamese)

- [x] 2.1 Create `docs/wiki/Getting-Started.md` and `docs/wiki/Getting-Started-vi.md` covering server vs. DM command availability, `/ping`, and the distinction between commands usable immediately without linking vs. commands requiring a linked HoYoLAB account; verify all command names match `src/GitcgNetCord.MainApp/Modules/Feats/` and `Program.cs`.
- [x] 2.2 Create `docs/wiki/Deck-and-Card-Lookup.md` and `docs/wiki/Deck-and-Card-Lookup-vi.md` documenting `/deck` (`sharingCode` including `account-decks` and `hoyolab-accounts` shortcuts, `type` choices `img-game-background` / `img-simplest` / `img-genshincards` while omitting unimplemented `text`, `validationRule`, and `lang`), `/tcg-card`, and automatic deck-code recognition (`🔍` / `❌` reactions and Copy button) in configured channels; verify all parameter names, defaults, and choices match `DeckSlashCommand.cs`, `TcgCardSlashCommand.cs`, `SharingDecodeType.cs`, `SharingCodeValidationRuleType.cs`, and `CardCodeGatewayHandler.cs`.
- [x] 2.3 Create `docs/wiki/HoYoLAB-Account-Management.md` and `docs/wiki/HoYoLAB-Account-Management-vi.md` documenting `/hoyolab add` (modal fields `ltuid_v2` and `ltoken_v2`, cookie retrieval steps, and token privacy notice), `/hoyolab list`, `/hoyolab switch`, `/hoyolab remove` (confirmation flow and soft-delete snapshot retention), and `/tcg` (`uid` / `server` auto-detection); verify all parameter names and behaviors match `HoyolabAccountsSlashCommand.cs`, `AddHoyolabAccountComponentInteraction.cs`, `RemoveHoyolabAccountSlashCommand.cs`, and `TcgSlashCommand.cs`.
- [x] 2.4 Create `docs/wiki/Card-Stats-and-Reports.md` and `docs/wiki/Card-Stats-and-Reports-vi.md` documenting `/card` (`version`, `from`, `to`, `minUseCount`, `topWinRateCount`, `topUseCount`), `/card-snapshot save|list|daily|delete` (1–50 char custom names, 04:00 AM server reset capture, system snapshot delete protection), and `/card-snapshot report subscribe|unsubscribe|list` (DM delivery + Discord privacy requirement, approved server threads + `/server report-channel add` dependency, and Suggested Report Servers discovery); verify all defaults and error/prerequisite rules match `CardSlashCommand.cs` and `CardSnapshotSlashCommand.cs`.

## 3. GitHub Wiki Sync Workflow & Verification

- [x] 3.1 Create `.github/workflows/sync-wiki.yml` triggered on `push` to `main` (`paths: ['docs/wiki/**', '.github/workflows/sync-wiki.yml']`) and `workflow_dispatch`, using `actions/checkout@v7` with `permissions: contents: write`, serialized `concurrency`, and native `git` sync (`rsync -a --delete --exclude='.git'`) into `https://github.com/${{ github.repository }}.wiki.git` (`master`) skipping empty commits; verify YAML syntax and confirm `ci.yml` and `docker-release.yml` remain unmodified.
- [x] 3.2 Validate all `docs/wiki/*.md` files (confirm zero `/duel` or `/deck` `text` references, zero broken internal wiki links or missing language-switcher banners, and consistent EN/VI pairing), and run existing xUnit test suites via `run-tests` (`dotnet test GitcgNetCord.slnx --configuration Release`) to confirm zero repository regressions.

## Workflow follow-up

- Merge changes from `dev` to `main` (or push to `main`) to trigger `.github/workflows/sync-wiki.yml` and verify via `gh run list --workflow sync-wiki.yml` / live GitHub Wiki pages that `_Sidebar.md` and all 10 bilingual pages render properly on `https://github.com/pk9r/gitcg-netcord/wiki` (switching to a `WIKI_PUSH_TOKEN` secret only if `GITHUB_TOKEN` lacks `.wiki.git` push permission).
- Archive this change with `/openspec-archive-change` once wiki sync verification succeeds.
