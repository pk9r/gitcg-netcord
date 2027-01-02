# Spec Delta

## MODIFIED Requirements

### Requirement: Configure Server Invite URL
The system SHALL provide a `/server invite set` slash command allowing guild administrators to configure a public invite URL for the server. All command descriptions, parameter descriptions, notices, and response messages SHALL be rendered in the resolved locale (`en-US` or `vi-VN`) per `bot-localization`.

#### Scenario: Successfully set server invite URL
- **GIVEN** a user with `ManageGuild` or `Administrator` permissions in a Discord guild
- **WHEN** the user executes `/server invite set url:https://discord.gg/example`
- **THEN** the system SHALL validate the URL format, persist the invite URL for the current guild in the database, and reply with a confirmation message in the resolved locale

#### Scenario: Set invite URL with invalid format
- **GIVEN** a user with `ManageGuild` permissions in a Discord guild
- **WHEN** the user executes `/server invite set url:not-a-valid-url`
- **THEN** the system SHALL reject the URL and reply with an error message in the resolved locale indicating that a valid HTTP or HTTPS Discord invite URL is required

#### Scenario: Non-admin invocation restriction
- **GIVEN** a user without `ManageGuild` or `Administrator` permissions in a Discord guild
- **WHEN** the user attempts to execute `/server invite set`
- **THEN** the system SHALL reject the invocation with an error message in the resolved locale stating that server management permissions are required

#### Scenario: Invocation outside a guild
- **GIVEN** a user executes `/server invite set` within a Direct Message (DM)
- **WHEN** the command is processed
- **THEN** the system SHALL reject the invocation with an error message in the resolved locale stating that the command can only be used inside a server

### Requirement: View Server Configuration Overview
The system SHALL provide a `/server overview show` slash command displaying an embed dashboard in the resolved locale (`en-US` or `vi-VN`) summarizing the server's invite URL, default bot language (`Auto`, `en-US`, or `vi-VN`), active card code channels, approved daily report channels, approved direct match-tracking channels, and administrative quick references. All titles, fields, and notices SHALL follow `bot-localization`.

#### Scenario: View overview with configured settings
- **GIVEN** a user with `ManageGuild` or `Administrator` permissions in a Discord guild with configured settings including a default language
- **WHEN** the user executes `/server overview show`
- **THEN** the system SHALL display an embed in the resolved locale showing the server invite URL, configured default language, the list of configured card code channels with their decode styles, the list of approved daily report channels, the list of approved direct match-tracking channels, and quick admin command hints including `/server match-channel add` and `/server language`

#### Scenario: View overview with empty configuration
- **GIVEN** a user with `ManageGuild` or `Administrator` permissions in a Discord guild with no invite URL, no default language override, and no registered channels
- **WHEN** the user executes `/server overview show`
- **THEN** the system SHALL display an embed in the resolved locale indicating that each setting is not configured (and default language is `Auto`), along with command guidance on how to configure them

#### Scenario: Non-admin invocation restriction
- **GIVEN** a user without `ManageGuild` or `Administrator` permissions in a Discord guild
- **WHEN** the user attempts to execute `/server overview show`
- **THEN** the system SHALL reject the invocation with an error message in the resolved locale stating that server management permissions are required

#### Scenario: Invocation outside a guild
- **GIVEN** a user executes `/server overview show` within a Direct Message (DM)
- **WHEN** the command is processed
- **THEN** the system SHALL reject the invocation with an error message in the resolved locale stating that the command can only be used inside a server

## ADDED Requirements

### Requirement: Configure Server Default Language
The system SHALL provide a `/server language` subcommand group (localized in Vietnamese metadata as `ngon-ngu`) allowing guild administrators to set, view, or reset (`Auto`) `DiscordGuildConfig.DefaultLocale` (`null`, `"en-US"`, or `"vi-VN"`). Setting or resetting the default language SHALL invalidate the guild's locale cache entry in `HybridCache`.

#### Scenario: Successfully set guild default language to Vietnamese
- **GIVEN** a user with `ManageGuild` or `Administrator` permissions in a Discord guild
- **WHEN** the user executes `/server language set locale:vi-VN`
- **THEN** the system SHALL persist `DiscordGuildConfig.DefaultLocale = "vi-VN"`, invalidate the guild locale cache, and reply with a confirmation message in the resolved locale

#### Scenario: Reset guild default language to Auto
- **GIVEN** a guild has `DiscordGuildConfig.DefaultLocale = "vi-VN"`
- **WHEN** an authorized administrator executes `/server language set locale:auto` (or `/server language reset`)
- **THEN** the system SHALL persist `DiscordGuildConfig.DefaultLocale = null`, invalidate the guild locale cache, and reply with a confirmation message in the resolved locale

#### Scenario: View current guild default language
- **GIVEN** a user with `ManageGuild` or `Administrator` permissions in a Discord guild
- **WHEN** the user executes `/server language view`
- **THEN** the system SHALL reply in the resolved locale displaying the current `DefaultLocale` (`Auto`, `en-US`, or `vi-VN`)

#### Scenario: Non-admin invocation restriction
- **GIVEN** a user without `ManageGuild` or `Administrator` permissions in a Discord guild
- **WHEN** the user attempts to execute `/server language set` or `/server language view`
- **THEN** the system SHALL reject the invocation with an error message in the resolved locale stating that server management permissions are required

#### Scenario: Invocation outside a guild
- **GIVEN** a user executes `/server language set` or `/server language view` within a Direct Message (DM)
- **WHEN** the command is processed
- **THEN** the system SHALL reject the invocation with an error message in the resolved locale stating that the command can only be used inside a server

#### Scenario: Reject unsupported locale value
- **GIVEN** an authorized administrator invokes `/server language set` with an unsupported locale value
- **WHEN** the command validates the locale parameter
- **THEN** the system SHALL reject the value with an error message in the resolved locale without modifying `DiscordGuildConfig`
