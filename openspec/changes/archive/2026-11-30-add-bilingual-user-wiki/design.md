# Design

## Context

See `proposal.md` for motivation and scope. Current repository and platform constraints shaping this design:
- **GitHub Wiki state**: `https://github.com/pk9r/gitcg-netcord.wiki.git` is already initialized with a default `Home.md` on branch `master` and has no `_Sidebar.md`.
- **GitHub Actions conventions**: `.github/workflows/ci.yml` uses `actions/checkout@v7` on `ubuntu-latest` (Node 24-native action majors) and intentionally avoids `paths-ignore` so required branch-protection checks never stall.
- **Verified user-facing bot surface (`src/GitcgNetCord.MainApp`)**:
  - `Program.cs`: `/ping`
  - `CardCodeModule.cs` / `DeckSlashCommand.cs`: `/deck` with `sharingCode` (including `"hoyolab-accounts"` and `"account-decks"` shortcuts), `type` (`img-game-background` default, `img-simplest`, `img-genshincards`; `text` currently throws `NotImplementedException`), `validationRule` (`Playable` default, `Decodable`), and `lang` (`en-us` default, 15 HoYoLAB locales including `vi-vn`).
  - `CardCodeGatewayHandler.cs`: automatic sharing-code detection in guild channels/threads registered via `/server cardcode add` (reactions `🔍` / `❌`, rendered deck image, Copy button).
  - `HoyolabGcgModule.cs` / `TcgSlashCommand.cs` / `TcgCardSlashCommand.cs` / `CardSlashCommand.cs`: `/tcg-card` (`cardId`, `lang`), `/tcg` (`uid`, `server` with auto-detection for 9/10-digit UIDs), `/card` (`version`, `from`, `to` defaulting to Present, `minUseCount` defaulting to `1%`, `topWinRateCount` defaulting to `5`, `topUseCount` defaulting to `10`).
  - `HoyolabAccountModule.cs` / `HoyolabAccountsSlashCommand.cs` / `AddHoyolabAccountComponentInteraction.cs` / `RemoveHoyolabAccountSlashCommand.cs`: `/hoyolab list|add|switch|remove` (`add` opens a modal requesting `ltuid_v2` and `ltoken_v2`; `remove` confirms and soft-deletes while preserving snapshot history).
  - `CardSnapshotModule.cs` / `CardSnapshotSlashCommand.cs`: `/card-snapshot save|list|daily|delete` (names 1–50 chars; daily capture runs at 04:00 AM server reset; only custom snapshots can be deleted) and `/card-snapshot report subscribe|unsubscribe|list` (works in DMs and in Threads under admin-approved parent channels, with Suggested Report Servers discovery).
  - `DuelModule.cs` (`/duel`): intentionally excluded from player documentation.
- **Language policy boundary**: `openspec/config.yaml` requires all in-Discord bot UI elements to remain English; external GitHub Wiki documentation is intentionally bilingual (English + Vietnamese).

## Goals / Non-Goals

**Goals:**
- Store all user-facing wiki pages under `docs/wiki/` in the main repository for PR reviewability and version alignment.
- Provide clean, parallel English and Vietnamese documentation with effortless language switching and a unified `_Sidebar.md`.
- Automate publishing `docs/wiki/` to `gitcg-netcord.wiki.git` (`master`) from `main` using minimal, standard GitHub Actions tooling.
- Document only verified, working user commands, parameters, defaults, and context requirements.

**Non-Goals:**
- Documenting `/duel` or unimplemented `/deck` `text` output mode.
- Adding Server Admin (`/server ...`) or Self-Hosting / Developer (Aspire, Docker, OpenBao, EF Core) wiki pages in Phase 1 (reserved as future placeholders in `Home` / `_Sidebar.md`).
- Bundling screenshot image assets under `docs/wiki/assets/` in Phase 1 (text-first Markdown with clear formatting and command examples).
- Modifying any C# source code, Discord bot behavior, Aspire AppHost, database schemas, `ci.yml`, or `docker-release.yml`.

## Decisions

### Decision 1: Flat Wiki Source Layout under `docs/wiki/` with `-vi.md` Suffix
- **Choice**: Place all Markdown pages directly inside `docs/wiki/` using `Page-Name.md` for English and `Page-Name-vi.md` for Vietnamese:
  - `_Sidebar.md`
  - `Home.md` / `Home-vi.md`
  - `Getting-Started.md` / `Getting-Started-vi.md`
  - `Deck-and-Card-Lookup.md` / `Deck-and-Card-Lookup-vi.md`
  - `HoYoLAB-Account-Management.md` / `HoYoLAB-Account-Management-vi.md`
  - `Card-Stats-and-Reports.md` / `Card-Stats-and-Reports-vi.md`
- **Rationale**: GitHub Wiki maps every page to `https://github.com/<owner>/<repo>/wiki/<Page-Slug>` in a flat namespace regardless of nested folders. Keeping `docs/wiki/` flat guarantees 1:1 filename-to-URL parity and prevents broken cross-page links.
- **Alternative Considered**: Subdirectories `docs/wiki/en/` and `docs/wiki/vi/` flattened during CI copy (rejected because relative links in repo preview and GitHub Wiki slugs would diverge, and duplicate filenames like `en/Home.md` and `vi/Home.md` would collide in GitHub Wiki without renaming anyway).

### Decision 2: Shared Bilingual `_Sidebar.md` and Top-of-Page Language Switcher
- **Choice**: Use a single `_Sidebar.md` listing each User Guide topic on one concise line with both language links (e.g., `- [Getting Started](Getting-Started) · [VI](Getting-Started-vi)`), plus placeholder section headings or notes for upcoming Admin / Self-Host guides. Place a consistent language-switcher banner at the top of every page (`🌐 **English** | [Tiếng Việt](Page-Name-vi)` on EN pages, `[English](Page-Name) | **Tiếng Việt**` on VI pages).
- **Rationale**: GitHub Wiki supports only one global `_Sidebar.md`. Pairing EN/VI links per line prevents doubling sidebar height while keeping both languages one click away from any page.
- **Alternative Considered**: Embedding both English and Vietnamese sections inside single combined pages (rejected because command tables and parameter references would become excessively long and harder to scan).

### Decision 3: Native Git Sync Workflow (`.github/workflows/sync-wiki.yml`)
- **Choice**: Create `.github/workflows/sync-wiki.yml` triggered on `push` to `main` filtered by `paths: ['docs/wiki/**', '.github/workflows/sync-wiki.yml']` plus `workflow_dispatch`. Use `actions/checkout@v7` (main repo) and standard `git` CLI to clone `https://x-access-token:${{ secrets.GITHUB_TOKEN }}@github.com/${{ github.repository }}.wiki.git` (branch `master`), mirror `docs/wiki/` into the cloned wiki working tree (`rsync -a --delete --exclude='.git'`), and commit/push only when `git status --porcelain` is non-empty. Set `permissions: contents: write` and `concurrency` to serialize wiki pushes.
- **Rationale**: Uses zero third-party marketplace wiki actions (matching the minimal supply-chain approach of `ci.yml`), handles file renames/deletions cleanly via `--delete`, avoids empty commits when docs are unchanged, and uses `GITHUB_TOKEN` without extra secrets by default.
- **Alternative Considered**: Using a third-party action (e.g., `Swiftaron/github-wiki-publish-action` or `Andrew-Chen-Wang/github-wiki-action`) (rejected to avoid external action pinning/Node deprecation maintenance).

### Decision 4: Accurate Command & UX Coverage Grounded in `MainApp`
- **Choice**: Structure the 5 page pairs around real user workflows verified in `src/GitcgNetCord.MainApp`:
  - Explicitly distinguish Guild-only vs. Guild + DM availability (`InteractionContextType.Guild`, `BotDMChannel`, `DMChannel`).
  - Document only the three working `/deck` image modes (`img-game-background`, `img-simplest`, `img-genshincards`) and the `"account-decks"` / `"hoyolab-accounts"` shortcuts.
  - Provide step-by-step text guidance for obtaining HoYoLAB `ltuid_v2` and `ltoken_v2` cookies safely (including privacy warning not to share tokens publicly and noting that `/hoyolab add` uses an ephemeral Discord modal).
  - Explain `/card-snapshot report subscribe` prerequisites clearly: daily snapshots must be enabled first (`/card-snapshot daily enabled:True`), and server subscriptions must be executed inside a Thread under a server-admin-approved channel (`/server report-channel add`), whereas DM subscriptions work directly in Bot DMs if Discord privacy settings allow DMs.
- **Rationale**: Prevents user confusion caused by hidden/unimplemented code paths (`text` mode, `/duel`) or missing prerequisites (DM privacy, thread parent approval, daily snapshot requirement).

## Risks / Trade-offs

- **[Risk: `GITHUB_TOKEN` lacks permission to push to `.wiki.git` under repo/org Actions settings]** → Mitigation: Declare explicit `permissions: contents: write` in `sync-wiki.yml` and test via `workflow_dispatch` after landing on `main`; if GitHub rejects `GITHUB_TOKEN` for `.wiki.git`, switch the clone/push credential expression to an optional `WIKI_PUSH_TOKEN` secret (`${{ secrets.WIKI_PUSH_TOKEN || secrets.GITHUB_TOKEN }}` or dedicated secret).
- **[Risk: `workflow_dispatch` registration delay]** → Mitigation: Note that GitHub Actions registers `workflow_dispatch` only once `.github/workflows/sync-wiki.yml` is present on the repository's default branch (`dev`), while `push` sync is scoped to `main` so work-in-progress docs on `dev` are not prematurely published until merged to `main`.
- **[Risk: Wiki links break if page filenames use spaces or nested paths]** → Mitigation: Enforce hyphenated flat filenames (`Page-Name.md`, `Page-Name-vi.md`) and validate every internal link slug in `_Sidebar.md` and all pages during review.
