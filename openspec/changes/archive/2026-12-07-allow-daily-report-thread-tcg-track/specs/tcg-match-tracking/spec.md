# Spec Delta

## MODIFIED Requirements

### Requirement: Manage match tracking notification destinations
The system SHALL allow users to subscribe, unsubscribe, and list match notification destinations in Direct Messages or approved server threads via `/tcg-track subscribe`, `/tcg-track unsubscribe`, and `/tcg-track destinations` in English, enforcing channel restrictions and permitting thread management only by the Discord thread owner, an active match-tracking subscriber in that thread, or an active daily-report subscriber in that thread.

#### Scenario: User subscribes in Direct Messages
- **GIVEN** a user executes `/tcg-track subscribe` inside a DM channel for their linked HoYoLAB account with tracking enabled
- **WHEN** the bot can resolve the user's DM channel
- **THEN** the system SHALL register the DM channel as an active match-tracking destination and reply with an ephemeral English confirmation

#### Scenario: Thread owner subscribes in an approved report thread
- **GIVEN** a user is the owner of a Discord thread whose parent channel is registered as an approved report channel and has match tracking enabled on their linked account
- **WHEN** the user executes `/tcg-track subscribe` inside that thread
- **THEN** the system SHALL register the thread as a match-tracking destination and reply with an ephemeral English confirmation

#### Scenario: Daily report subscriber subscribes in a bot-created daily report thread
- **GIVEN** a user is not the Discord `OwnerId` of a thread (for example, the thread was created by the bot for daily reports) whose parent channel is registered as an approved report channel, the user has an active daily-report subscription in that thread, and has match tracking enabled on their linked account
- **WHEN** the user executes `/tcg-track subscribe` inside that thread
- **THEN** the system SHALL register the thread as a match-tracking destination and reply with an ephemeral English confirmation

#### Scenario: Daily report subscriber unsubscribes in a bot-created daily report thread
- **GIVEN** a user is an active daily-report subscriber in a bot-created thread and has an active match-tracking subscription for their linked account in that thread
- **WHEN** the user executes `/tcg-track unsubscribe` inside that thread
- **THEN** the system SHALL remove the match-tracking subscription from that thread and reply with an ephemeral English confirmation

#### Scenario: Non-owner attempts to subscribe or unsubscribe in a thread
- **GIVEN** a user is neither the owner of the thread, nor an active match-tracking subscriber in that thread, nor an active daily-report subscriber in that thread
- **WHEN** the user executes `/tcg-track subscribe` or `/tcg-track unsubscribe` inside the thread
- **THEN** the system SHALL deny the action with an ephemeral English permission error

#### Scenario: User with disabled daily report subscription and no match-tracking subscription attempts to subscribe in a bot-created thread
- **GIVEN** a user is not the Discord owner of a thread, has no active match-tracking subscription in that thread, and only has a disabled daily-report subscription (`IsEnabled = false`) in that thread
- **WHEN** the user executes `/tcg-track subscribe` or `/tcg-track unsubscribe` inside that thread
- **THEN** the system SHALL deny the action with an ephemeral English permission error

#### Scenario: User attempts to subscribe in an unapproved thread or non-thread guild channel
- **GIVEN** a user executes `/tcg-track subscribe` inside a regular server text channel or inside a thread whose parent channel is not approved
- **WHEN** the command is processed
- **THEN** the system SHALL reject the subscription with an ephemeral English message explaining that server match tracking requires a thread under an approved report channel (or Direct Messages)

#### Scenario: User lists active destinations
- **GIVEN** a user has match-tracking subscriptions in Direct Messages and/or server threads
- **WHEN** the user executes `/tcg-track destinations`
- **THEN** the system SHALL display an ephemeral English embed listing each subscribed account UID and destination (DM or thread mention)
