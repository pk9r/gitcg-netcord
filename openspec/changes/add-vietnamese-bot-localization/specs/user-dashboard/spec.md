# Spec Delta

## MODIFIED Requirements

### Requirement: Unified Ephemeral Dashboard Entry Point
The system SHALL provide a `/dashboard` slash command available in guilds, bot DMs, and user DMs that responds with an ephemeral Components V2 interactive hub populated from persisted database state without eagerly calling external HoYoLAB APIs. All command descriptions, view titles, labels, notices, and error messages SHALL be rendered in the user's resolved locale (`en-US` or `vi-VN`) per `bot-localization`.

#### Scenario: Open dashboard with a linked active account
- **GIVEN** a Discord user with at least one linked HoYoLAB account and an active account configured
- **WHEN** the user executes `/dashboard` in a guild channel, thread, or Direct Message
- **THEN** the system SHALL respond ephemerally in the user's resolved locale with the Overview view displaying the active UID and region, linked account count, daily snapshot status, daily report destination summary, match-tracking status, tracked match count, navigation controls, language preference selector, and quick-action buttons

#### Scenario: Open dashboard with no linked accounts
- **GIVEN** a Discord user with zero linked HoYoLAB accounts
- **WHEN** the user executes `/dashboard`
- **THEN** the system SHALL respond ephemerally in the user's resolved locale with an onboarding state explaining that no HoYoLAB account is linked, presenting a quick-action button to launch the account-linking modal and a language preference selector

#### Scenario: Existing slash commands remain operational
- **GIVEN** `/dashboard` is registered alongside existing bot commands
- **WHEN** a user executes existing slash commands such as `/hoyolab`, `/card`, `/card-snapshot`, `/tcg-track`, `/tcg`, `/deck`, `/tcg-card`, or `/duel`
- **THEN** all existing commands SHALL continue to behave according to their existing specifications without breaking changes

## ADDED Requirements

### Requirement: Interactive Language Preference Selection in Dashboard
The system SHALL provide a language preference `StringMenu` in `/dashboard` allowing the invoking user to choose between `Auto`, `English` (`en-US`), and `Tiếng Việt` (`vi-VN`). Selecting an option SHALL persist `DiscordUser.PreferredLocale` (`null`, `"en-US"`, or `"vi-VN"`), invalidate the locale cache entry, and immediately re-render the current dashboard view in the newly resolved language.

#### Scenario: User switches language preference to Vietnamese in dashboard
- **GIVEN** a user opens `/dashboard` while resolved to `en-US`
- **WHEN** the user selects `Tiếng Việt` (`vi-VN`) from the dashboard language selector
- **THEN** the system SHALL persist `DiscordUser.PreferredLocale = "vi-VN"`, invalidate the cached locale, and immediately update the dashboard message in place in Vietnamese

#### Scenario: User resets language preference to Auto
- **GIVEN** a user has `DiscordUser.PreferredLocale = "vi-VN"`
- **WHEN** the user selects `Auto` from the dashboard language selector
- **THEN** the system SHALL persist `DiscordUser.PreferredLocale = null`, invalidate the cached locale, and immediately re-render the dashboard using the fallback chain (`Guild.DefaultLocale` → Discord interaction locale → `en-US`)

#### Scenario: Reject language change for unauthorized or mismatched user interaction
- **GIVEN** a dashboard language selector interaction carries a target user context
- **WHEN** a different Discord user attempts to trigger the component interaction
- **THEN** the system SHALL reject the interaction in the interacting user's resolved locale and SHALL NOT modify another user's `PreferredLocale`

#### Scenario: Language selector works in DM and unlinked onboarding state
- **GIVEN** a user has zero linked HoYoLAB accounts or opens `/dashboard` inside a Direct Message
- **WHEN** the user selects `Tiếng Việt` (`vi-VN`) from the dashboard language selector
- **THEN** the system SHALL create or update the `DiscordUser` record with `PreferredLocale = "vi-VN"` and re-render the onboarding or DM dashboard view in Vietnamese
