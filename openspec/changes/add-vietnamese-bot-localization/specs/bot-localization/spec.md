# Spec Delta

## Purpose

Provides Vietnamese (`vi-VN`) and English (`en-US`) localization for `GitcgNetCord.MainApp` Discord bot responses, command metadata, non-AI gateway handlers, and background notification deliveries, using a shared JSON message catalog with `HybridCache`-backed locale resolution and automatic game-content language defaulting.

## ADDED Requirements

### Requirement: Shared JSON Message Catalog and Parity
The system SHALL provide a shared localization catalog in `src/GitcgNetCord.Core/Localization/` backed by JSON resource files (`messages.en-US.json` and `messages.vi-VN.json`) supporting named placeholders (e.g., `{nickname}`, `{count}`). Missing keys in `vi-VN` SHALL fall back to `en-US` without throwing. Data serialization, storage, and numeric parsing SHALL remain culture-invariant regardless of the resolved display locale.

#### Scenario: Resolve localized message with named placeholders
- **GIVEN** `messages.en-US.json` and `messages.vi-VN.json` both define a key with `{nickname}` and `{count}` placeholders
- **WHEN** the catalog formats the key for `vi-VN` with `nickname` and `count` values
- **THEN** the system SHALL return the Vietnamese template with both named placeholders substituted and SHALL NOT alter culture-invariant numeric serialization elsewhere

#### Scenario: Missing Vietnamese key falls back to English
- **GIVEN** a message key exists in `messages.en-US.json` but is absent from `messages.vi-VN.json`
- **WHEN** the catalog resolves that key for `vi-VN`
- **THEN** the system SHALL return the `en-US` string for that key without throwing an exception

#### Scenario: Automated parity verification rejects mismatched keys or placeholders
- **GIVEN** unit tests inspect `messages.en-US.json` and `messages.vi-VN.json`
- **WHEN** the test suite executes
- **THEN** every key and every named placeholder set in `messages.en-US.json` SHALL match `messages.vi-VN.json`

### Requirement: Persisted Locale Preferences and Precedence Resolution
The system SHALL store nullable `PreferredLocale` on `DiscordUser` and `DefaultLocale` on `DiscordGuildConfig` (max 16 chars; `null` = Auto, `"en-US"`, `"vi-VN"`), cached in `HybridCache` with invalidation on update. Precedence: interactions (`User→Guild→client→en-US`), gateway handlers (guild `User→Guild→en-US`, DM `User→en-US`), deliveries (DM `User→en-US`, thread `User→Guild→en-US`, channel `Guild→en-US`).

#### Scenario: User preference overrides guild default and interaction locale
- **GIVEN** a guild has `DefaultLocale = "en-US"` and a user has `PreferredLocale = "vi-VN"`
- **WHEN** the user invokes a Discord interaction with Discord client locale `en-US`
- **THEN** the resolver SHALL return `vi-VN`

#### Scenario: Guild default applies when user preference is Auto
- **GIVEN** a guild has `DefaultLocale = "vi-VN"` and a user has `PreferredLocale = null`
- **WHEN** the user invokes a Discord interaction with Discord client locale `en-US`
- **THEN** the resolver SHALL return `vi-VN`

#### Scenario: Interaction locale applies when both user and guild are Auto
- **GIVEN** both `User.PreferredLocale` and `Guild.DefaultLocale` are `null`
- **WHEN** the user invokes a Discord interaction with Discord client locale `vi`
- **THEN** the resolver SHALL return `vi-VN`

#### Scenario: Invalid or unsupported locale falls back to English
- **GIVEN** both `User.PreferredLocale` and `Guild.DefaultLocale` are `null`
- **WHEN** a user invokes a Discord interaction with Discord client locale `ja` or an unrecognized value
- **THEN** the resolver SHALL return `en-US`

#### Scenario: Background delivery resolves locale by destination type
- **GIVEN** a tracked account owner has `PreferredLocale = "vi-VN"` and a guild has `DefaultLocale = "en-US"`
- **WHEN** background notifications are delivered to the owner's DM, the owner's personal thread, and a shared guild channel
- **THEN** the DM and personal thread SHALL render in `vi-VN` while the shared guild channel SHALL render in `en-US`

#### Scenario: Cache invalidation takes effect immediately after update
- **GIVEN** a user's or guild's locale preference is cached in `HybridCache` as `en-US`
- **WHEN** the user updates `PreferredLocale` or an admin updates `DefaultLocale` to `vi-VN`
- **THEN** the resolver cache entry SHALL be invalidated and subsequent resolutions SHALL return `vi-VN`

#### Scenario: Thread owner isolation on thread-scoped actions
- **GIVEN** a guild thread is owned by User A with `PreferredLocale = "vi-VN"`
- **WHEN** User B (not the thread owner) attempts a thread-owner-restricted subscription action
- **THEN** the system SHALL reject the action with a permission error rendered in User B's resolved locale

### Requirement: Discord Command Metadata Localization (Hybrid ASCII)
The system SHALL register Vietnamese (`vi`) command metadata via NetCord's `JsonLocalizationsProvider` from `src/GitcgNetCord.MainApp/Localization/`. Vietnamese command/subcommand/option names SHALL use lowercase ASCII without diacritics while keeping familiar nouns (`card`, `deck`, `tcg`, `server`, `dashboard`, `hoyolab`); descriptions and static choices SHALL be in Vietnamese. Operator-only commands and internal logs SHALL remain English-only.

#### Scenario: Familiar nouns retained with ASCII Vietnamese subcommands and options
- **GIVEN** the bot registers application commands with `JsonLocalizationsProvider`
- **WHEN** Vietnamese (`vi`) command metadata is inspected
- **THEN** top-level nouns `card`, `deck`, `tcg`, `server`, `dashboard`, and `hoyolab` SHALL keep their canonical English names, descriptive subcommands/options (e.g., `ngon-ngu`, `bat`, `tat`, `lich-su`, `thong-ke`) SHALL use lowercase ASCII without diacritics, and descriptions/static choices SHALL be localized in Vietnamese

#### Scenario: Operator-only command remains English-only
- **GIVEN** `UpdateEmojisSlashCommand` is registered
- **WHEN** command metadata and responses are inspected
- **THEN** `/update-emojis` SHALL remain English-only

### Requirement: Game Content Language Default Coupling
When a user omits the optional `language` parameter in card or deck lookup commands (`/deck`, `/tcg-card`, `/deck scan`), or invokes `ScanDeckImageMessageCommand` (context menu) or `CardCodeGatewayHandler`, the system SHALL default the game content language to `vi-vn` when the resolved bot UI locale is `vi-VN`, and `en-us` otherwise. Explicit `language` arguments SHALL always override the default.

#### Scenario: Omitted language parameter follows resolved Vietnamese locale
- **GIVEN** a user's resolved bot UI locale is `vi-VN`
- **WHEN** the user runs `/deck`, `/tcg-card`, `/deck scan` without specifying `language`, or runs `ScanDeckImageMessageCommand` or posts a deck code in a `CardCodeGatewayHandler` channel
- **THEN** the system SHALL query game content using `vi-vn`

#### Scenario: Explicit language parameter overrides bot UI locale
- **GIVEN** a user's resolved bot UI locale is `vi-VN`
- **WHEN** the user runs `/deck`, `/tcg-card`, or `/deck scan` with `language: en-us` (or `ja-jp`)
- **THEN** the system SHALL query game content using the explicitly supplied language

### Requirement: Bot Text vs Dynamic API Data Boundaries
Phase 1 localization SHALL translate bot-owned text, embeds, buttons, modals, errors, and known fixed enums (`MatchType`, Win/Loss, snapshot/validation types) while leaving dynamic HoYoLAB API strings unchanged. AI gateway handlers, SkiaSharp rendered images, and Blazor Web Auth pages are deferred to Phase 2.

#### Scenario: Fixed match notification labels translated without mutating dynamic API data
- **GIVEN** a tracked match notification is delivered in `vi-VN` for a known match type and player nickname `"Traveler"`
- **WHEN** the notification embed is rendered
- **THEN** the bot's headings, Win/Loss label, and mapped `MatchType` label SHALL be rendered in Vietnamese while the player nickname `"Traveler"` and any raw API error code remain unaltered
