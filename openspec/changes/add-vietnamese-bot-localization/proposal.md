# Proposal

## Why

The `gitcg-netcord` community already has a large Vietnamese player base, Vietnamese wiki documentation (`docs/wiki/*-vi.md`), and Vietnamese tournament tooling (`GitcgNetCord.Tournament`), yet `GitcgNetCord.MainApp` currently hardcodes all user-facing Discord bot responses, embeds, buttons, modals, and command metadata in English. Adding **Phase 1 Vietnamese (`vi-VN`) localization** enables Vietnamese players and servers to use the Discord bot natively while keeping English (`en-US`) as the default and fallback language.

Tracked by GitHub issue: https://github.com/pk9r/gitcg-netcord/issues/126

## What Changes

- **New shared localization infrastructure** in `src/GitcgNetCord.Core/Localization/`:
  - Shared JSON message catalogs (`messages.en-US.json`, `messages.vi-VN.json`) using named placeholders (e.g., `{nickname}`, `{count}`) loaded into a singleton catalog service with `en-US` fallback.
  - Automated unit tests verifying key parity and placeholder parity between `en-US` and `vi-VN`.
  - Culture-invariant formatting preserved for data serialization, storage, and numeric parsing (never letting `vi-VN` comma decimals corrupt stored or parsed values).
- **Database schema & caching** (no new external services, no new Aspire AppHost resources; reuses existing PostgreSQL + `HybridCache`):
  - Add nullable `PreferredLocale` (`string?`, max length 16; `null` = Auto) to `DiscordUser`.
  - Add nullable `DefaultLocale` (`string?`, max length 16; `null` = Auto) to `DiscordGuildConfig`.
  - Schema changes applied via EF Core CLI migration (`dotnet ef migrations add` / `dotnet ef database update` pointing to `src/GitcgNetCord.MainApp`); no runtime migrations.
  - `HybridCache`-backed locale resolver with explicit invalidation on preference updates.
- **Locale resolution precedence**:
  - Discord interactions: `User.PreferredLocale` → `Guild.DefaultLocale` → Discord interaction locale (`vi` → `vi-VN`) → `en-US`.
  - Non-AI message-triggered Gateway Handlers (`CardCodeGatewayHandler`, `ReplaysGatewayHandler`): in guilds `User → Guild → en-US`; in DMs `User → en-US`.
  - Background deliveries (`DailyReportDeliveryService`, `MatchNotificationDeliveryService`):
    - DM destinations: `User → en-US`.
    - Personal thread destinations: `User → Guild → en-US`.
    - Shared guild channel destinations: `Guild → en-US`.
- **Configuration UX**:
  - User preference selector inside `/dashboard` (`Auto` / `English` / `Tiếng Việt`) that persists `PreferredLocale` and immediately re-renders the dashboard in the newly resolved language.
  - New `/server language` subcommand (guild-only, `ManageGuild` or `Administrator` required) allowing server admins to set, view, or reset (`Auto`) `DiscordGuildConfig.DefaultLocale`.
  - No standalone top-level `/language` command.
- **Discord command metadata localization (`NetCord.Services.ApplicationCommands.JsonLocalizationsProvider`)**:
  - JSON metadata in `src/GitcgNetCord.MainApp/Localization/` providing `vi` localizations for command names, subcommand names, option names, descriptions, and static choices.
  - Hybrid ASCII (no diacritics) naming scheme: retain familiar nouns (`card`, `deck`, `tcg`, `server`, `dashboard`, `hoyolab`) and localize descriptive subcommands/options in lowercase ASCII without diacritics (e.g., `ngon-ngu`, `bat`, `tat`, `lich-su`, `thong-ke`).
- **Bot text localization (Phase 1 scope)**:
  - Player-facing and server-admin slash commands (`src/GitcgNetCord.MainApp/Commands/Slash/` excluding `UpdateEmojisSlashCommand.cs`), context menu (`ScanDeckImageMessageCommand.cs`), autocomplete providers, component interactions & builders, non-AI gateway handlers (`CardCodeGatewayHandler`, `ReplaysGatewayHandler`), and background notification services (`DailyReportDeliveryService`, `MatchNotificationDeliveryService`).
  - Translate bot-owned fixed labels and known enums (`MatchType`, Win/Loss status, validation/snapshot types); keep dynamic HoYoLAB API strings (player nicknames, API card names, raw error codes) untouched.
- **Game card/content lookup coupling**:
  - When the optional `language` parameter is omitted on `/deck`, `/tcg-card`, or `/deck scan`, and during `ScanDeckImageMessageCommand` and `CardCodeGatewayHandler` invocations, default the game content language to `vi-vn` when the resolved bot UI locale is `vi-VN` (otherwise `en-us`). Explicit `language` parameters always take precedence.
- **Out of scope (deferred to Phase 2)**:
  - SkiaSharp rendered images (`src/GitcgSkia/ImageCreators/` — `card-stats-image-rendering`, `skia-image-preview`, `deck-image-rendering` image text).
  - Blazor Web Auth UI (`HoyolabLogin.razor`, `Components/Auth/*`, `hoyolab-web-auth`).
  - AI gateway handlers (`DeckEditorGatewayHandler`, `DuelAssistantGatewayHandler`).
  - Developer/operator-only commands (`UpdateEmojisSlashCommand` / `application-emoji-management`) and internal logs remain English-only.
- **Documentation & repo policy updates**:
  - Update `AGENTS.md`, `openspec/config.yaml`, and relevant `docs/wiki/*.md` / `docs/wiki/*-vi.md` pages to reflect the bilingual (`en-US` / `vi-VN`) `MainApp` policy and new settings UX.

## Capabilities

### New Capabilities
- `bot-localization`: Shared JSON message catalog (`en-US` / `vi-VN`) with named placeholders and fallback, `HybridCache`-backed locale resolution across interactions/gateway handlers/background deliveries, NetCord `JsonLocalizationsProvider` command metadata localization (hybrid ASCII `vi`), game content language default coupling, and parity tests.

### Modified Capabilities
- `user-dashboard`: Adds an interactive language preference selector (`Auto`, `English`, `Tiếng Việt`) in `/dashboard` with immediate in-place re-render, and updates the rendering language contract from English-only to the user's resolved locale (`en-US` or `vi-VN`).
- `server-configuration`: Adds `/server language` subcommand (with `ManageGuild`/`Administrator` and guild-only restrictions) to configure, view, or reset the guild's default locale (`Auto`, `en-US`, `vi-VN`), includes it in `/server overview show`, and updates the rendering language contract from English-only to the resolved locale (`en-US` or `vi-VN`).

## Impact

- **Infrastructure**: No new Aspire resources, containers, or external services. Reuses existing PostgreSQL database (two nullable `varchar(16)` columns added via EF Core migration) and existing `HybridCache` (already registered in `MainApp`).
- **Core (`src/GitcgNetCord.Core`)**: `DiscordUser`, `DiscordGuildConfig`, `AppDbContext`, new `Localization/` catalog & resolver services, `DailyReportDeliveryService`, `MatchNotificationDeliveryService`.
- **MainApp (`src/GitcgNetCord.MainApp`)**: EF Core migration, `Extensions.cs` (DI + `JsonLocalizationsProvider`), `Localization/` command metadata JSON, 14 slash commands, `ScanDeckImageMessageCommand`, autocomplete providers, component interactions/builders, `CardCodeGatewayHandler`, `ReplaysGatewayHandler`, `HoyolabAccountResponseHelper`, `HoyolabWebAuthCompletionService` (Discord completion message only).
- **Tests (`tests/GitcgNetCord.MainApp.Tests`)**: New catalog parity, placeholder, locale resolver, cache invalidation, `/server language`, `/dashboard` language selector, and game-language default tests.
- **Note on existing English-only specs**: Existing player-facing specs (`cardcode-channel-management`, `card-daily-thread-report`, `card-periodic-stats`, `deck-image-scanning`, `hoyolab-account-management`, `tcg-match-tracking`) remain functionally identical except their user-facing text follows `bot-localization` instead of being English-only. `application-emoji-management` remains English-only; `card-stats-image-rendering`, `skia-image-preview`, and `hoyolab-web-auth` remain unchanged in Phase 1.
- **Breaking changes**: None for existing English users (`null` defaults resolve to `en-US` when Discord locale is not `vi`, and all existing English command names remain valid).
