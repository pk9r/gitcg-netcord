# Design

## Context

See `proposal.md` for motivation and scope. Technically, `GitcgNetCord.MainApp` runs on .NET 11 / C# 15 with NetCord `1.0.0-beta.32`, EF Core 11.0 (PostgreSQL), and `HybridCache` (already registered in `Program.cs`). `GitcgNetCord.Core` hosts EF entities (`DiscordUser`, `DiscordGuildConfig`), `AppDbContext`, and background delivery services (`DailyReportDeliveryService`, `MatchNotificationDeliveryService`). `NetCord.Services.ApplicationCommands` already ships `JsonLocalizationsProvider` with source-generated JSON deserialization (`LocalizationSerializerContext`).

Currently:
- Neither `DiscordUser` nor `DiscordGuildConfig` has a locale column.
- `Program.cs` / `Extensions.cs` registers `.AddApplicationCommands()` without a `LocalizationsProvider`.
- All 15 slash commands, 1 context menu, 9 autocomplete providers, 14 component interactions/builders, non-AI gateway handlers (`CardCodeGatewayHandler`, `ReplaysGatewayHandler`), and both background delivery services embed English string literals directly.
- `DeckEditorGatewayHandler` and `DuelAssistantGatewayHandler` are AI-driven (Semantic Kernel) and are explicitly deferred out of Phase 1.

## Goals / Non-Goals

**Goals:**
- Single shared JSON message catalog (`en-US` default/fallback + `vi-VN`) usable by both `GitcgNetCord.Core` and `GitcgNetCord.MainApp`.
- Deterministic, low-overhead locale resolution backed by `HybridCache` with immediate invalidation on write.
- Zero runtime database migrations; schema evolution strictly via `dotnet ef` CLI tooling.
- NetCord-native command metadata localization (`JsonLocalizationsProvider`) using hybrid ASCII Vietnamese names.
- Automated unit tests guaranteeing key parity, named-placeholder parity, precedence rules, cache invalidation, and culture-invariant formatting safety.

**Non-Goals:**
- Localizing SkiaSharp rendered images (`GitcgSkia`), Blazor Web Auth UI (`HoyolabLogin.razor`, `Components/Auth/*`), or AI gateway handlers (`DeckEditorGatewayHandler`, `DuelAssistantGatewayHandler`).
- Localizing developer/operator-only commands (`UpdateEmojisSlashCommand`) or internal logs.
- Introducing any new external dependency, database server, or Aspire AppHost resource.
- Changing HoYoLAB API data contracts or translating dynamic API strings.

## Decisions

### 1. Layered Architecture Separation
- **Domain / Persistence Layer (`GitcgNetCord.Core/Entities/`, `AppDbContext`)**:
  - Add `public string? PreferredLocale { get; set; }` (max length 16) to `DiscordUser`.
  - Add `public string? DefaultLocale { get; set; }` (max length 16) to `DiscordGuildConfig`.
  - Keep `null` as the sentinel for `Auto` so existing rows require no data backfill and automatically follow the fallback chain.
- **Localization Service Layer (`GitcgNetCord.Core/Localization/`)**:
  - `BotLocale` constants/helper (`EnUs = "en-US"`, `ViVn = "vi-VN"`, normalization helper mapping Discord `"vi"` / `"vi-VN"` → `"vi-VN"`, validation helper, and mapping to HoYoLAB card language `"vi-vn"` / `"en-us"`).
  - `IBotLocalizer` / `JsonBotLocalizer` (singleton): loads `messages.en-US.json` and `messages.vi-VN.json` embedded resources at startup into frozen dictionaries (`FrozenDictionary<string, string>`). Supports `Get(locale, key)` and `Format(locale, key, params (string Name, object? Value)[])` or dictionary/anonymous-object placeholder substitution with `{name}` syntax. Fallback order: requested locale → `en-US` → key string itself (never throws on missing key).
  - `IBotLocaleResolver` / `BotLocaleResolver` (scoped): resolves `en-US` or `vi-VN` for interactions, gateway messages, and background deliveries using `HybridCache` (`locale:user:{userId}` and `locale:guild:{guildId}`) with a reasonable TTL (e.g., 30 minutes) and explicit `InvalidateUserAsync(userId)` / `InvalidateGuildAsync(guildId)` called from update paths.
  - `FixedLabelLocalizer` helper (or keys inside `messages.*.json`): translates known fixed enums/labels (`MatchType`, Win/Loss, snapshot types, validation rules).
- **NetCord Presentation Layer (`GitcgNetCord.MainApp/`)**:
  - `src/GitcgNetCord.MainApp/Localization/commands.json` (or per-culture structure supported by `JsonLocalizationsProvider` — verified against NetCord `1.0.0-beta.32`'s `LocalizationSerializerContext` schema).
  - Register `LocalizationsProvider` in `AddApplicationCommands(...)` inside `Extensions.cs`.
  - Thin helper extension methods on interaction contexts to resolve the active locale once per handler invocation and pass it into builders/formatters.
  - Update `UserDashboardComponentBuilder` and `DashboardComponentInteraction` to include the `Auto` / `English` / `Tiếng Việt` `StringMenu` and immediately re-render the active view after saving `DiscordUser.PreferredLocale` and invalidating cache.
  - Add `/server language` subcommand group (`set`, `view`, `reset`) in `ServerSlashCommand.cs` reusing existing `ManageGuild` / `Administrator` and guild-only guards, and surface the configured default language in `/server overview show`.

### 2. Why Custom JSON Catalog Instead of `.resx` + `IStringLocalizer`
- **Chosen**: Embedded JSON files (`messages.en-US.json`, `messages.vi-VN.json`) loaded into `FrozenDictionary<string, string>` with `{name}` placeholders.
- **Why**: Much cleaner git diffs for translation reviews, easy key grouping (dotted keys like `dashboard.language.updated`), matches NetCord's JSON metadata workflow, avoids `CultureInfo.CurrentUICulture` ambient thread-static pitfalls in async background deliveries, and makes placeholder parity testing straightforward via regex + `System.Text.Json`.
- **Alternative considered**: `.resx` + `Microsoft.Extensions.Localization`. Rejected per user preference for JSON diff readability and explicit locale passing.

### 3. Culture-Invariant Formatting Safety
- Format numeric/percentage/date values used in storage, logs, or API payloads with `CultureInfo.InvariantCulture`.
- Never mutate `CultureInfo.CurrentCulture` or `CultureInfo.CurrentUICulture` globally during bot interactions or background jobs.
- Pass `locale` explicitly into `IBotLocalizer.Format(...)` so concurrent Discord interactions for different users never leak locale across async continuations.

### 4. Hybrid ASCII Naming for Vietnamese Command Metadata
- Discord allows Unicode letters in command names, but typing Vietnamese diacritics across desktop/mobile IMEs causes friction and breaks muscle memory.
- Keep canonical English nouns (`card`, `deck`, `tcg`, `server`, `dashboard`, `hoyolab`) and localize descriptive subcommands/options in lowercase ASCII without diacritics (e.g., `ngon-ngu`, `bat`, `tat`, `lich-su`, `thong-ke`, `quet`, `xem`, `dat`, `xoa`).
- Full Vietnamese diacritics ARE used in descriptions, static choice display names, embed titles/bodies, buttons, modals, and replies.

### 5. Game Content Language Default Coupling
- Centralize `BotLocale.ToHoyolabLanguage(string resolvedLocale)` returning `"vi-vn"` for `vi-VN` and `"en-us"` otherwise.
- In `/deck`, `/tcg-card`, and `/deck scan`, make `language` nullable/optional when omitted (or keep default `null` resolved via `BotLocale.ToHoyolabLanguage(locale)`).
- In `ScanDeckImageMessageCommand` and `CardCodeGatewayHandler`, pass `BotLocale.ToHoyolabLanguage(locale)` directly.
- Explicit user-provided `language` parameters always take precedence.

### 6. Database Migration Policy
- Generate migration with:
  `dotnet ef migrations add AddLocalePreferences --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`
- Apply with:
  `dotnet ef database update --project src/GitcgNetCord.MainApp --startup-project src/GitcgNetCord.MainApp`
- Zero runtime migration calls (`Database.Migrate()`, `EnsureCreated()`, DDL) in `Program.cs` or background workers.
- No changes needed in `AppHost` or `ServiceDefaults` because PostgreSQL and `HybridCache` are already wired.

### 7. Deferral of Phase 2 Surfaces
- `DeckEditorGatewayHandler` and `DuelAssistantGatewayHandler` (AI prompts), `GitcgSkia` rendered images (need Vietnamese diacritic glyph audit + layout expansion checks), and Blazor Web Auth UI (`HoyolabLogin.razor`, `Components/Auth/*`) remain untouched in Phase 1 to keep the PR focused and shippable.
- Note: `HoyolabWebAuthCompletionService`'s **Discord completion message** (sent back to the user in Discord via `DiscordHoyolabLinkNotifier` / `HoyolabAccountResponseHelper`) IS localized in Phase 1 because it's a Discord bot message.

## Risks / Trade-offs

- **[Large surface area across ~40 MainApp/Core files]** → Migrate systematically layer-by-layer (Core catalog & resolver → Migration → Delivery services → Dashboard/Server settings → Commands/Interactions/GatewayHandlers → NetCord JSON metadata → Tests) and enforce key/placeholder parity via unit tests.
- **[Discord slash command localization limit / invalid regex]** → Validate every `vi` command/subcommand/option name in unit tests against Discord's lowercase ASCII pattern (`^[a-z0-9_-]{1,32}$`) and Discord description length limit (`<= 100` chars).
- **[Stale locale cache across multi-instance deployments]** → `HybridCache` uses Redis L2 backing in `MainApp`, so `RemoveAsync` clears both L1 and L2 (or falls back to TTL expiration if a process had an L1 hit until invalidation propagates).
- **[Vietnamese text length exceeding Discord embed/button/select limits]** → Add unit tests asserting localized button labels (`<= 80` chars), select option labels/descriptions (`<= 100` chars), and command descriptions (`<= 100` chars) stay within Discord API limits.
- **[Existing English-only specs & contributor rules conflict]** → Explicitly update `AGENTS.md`, `openspec/config.yaml`, and document the superseding `bot-localization` capability in `proposal.md` so contributors and agents follow the new bilingual policy.

## Migration Plan

1. Add nullable columns (`PreferredLocale`, `DefaultLocale`) via `dotnet ef migrations add` / `database update` (fully backward-compatible; existing rows stay `null` = Auto).
2. Deploy updated `MainApp` (and any service referencing `Core` delivery services). All existing English users see zero breaking changes.
3. On bot startup, NetCord syncs updated command metadata containing `vi` localizations.
4. **Rollback**: Revert binary deployment; nullable columns are ignored by prior versions and require no destructive schema rollback.
