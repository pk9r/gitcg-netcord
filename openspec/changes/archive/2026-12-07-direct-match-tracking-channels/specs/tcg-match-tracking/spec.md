# Spec Delta

## ADDED Requirements

### Requirement: Manage approved direct match-tracking channels
The system SHALL allow guild administrators (`ManageGuild` or `Administrator` permissions) to register, unregister, and list text-capable server channels approved for direct TCG match-tracking subscriptions via `/server match-channel add`, `/server match-channel remove`, and `/server match-channel list` in English.

#### Scenario: Register approved direct match-tracking channel
- **GIVEN** a user with `ManageGuild` or `Administrator` permissions inside a Discord guild
- **WHEN** the user executes `/server match-channel add` specifying a text-capable guild channel (or omitting `channel` inside a valid guild text channel)
- **THEN** the system SHALL persist that channel as an approved direct match-tracking channel for the guild and reply with an ephemeral English confirmation message

#### Scenario: Reject non-text channel or thread during match-channel registration
- **GIVEN** an authorized guild administrator executes `/server match-channel add` inside a Discord thread or specifies a thread, forum, category, or voice channel
- **WHEN** the command is processed
- **THEN** the system SHALL reject the request with an ephemeral English error explaining that only standard guild text or announcement channels can be registered for direct match tracking

#### Scenario: Unregister match-tracking channel disables active subscriptions
- **GIVEN** a guild text channel is registered as an approved direct match-tracking channel and one or more users have active `MatchTrackingDestination` subscriptions targeting that channel
- **WHEN** an authorized administrator executes `/server match-channel remove` for that channel
- **THEN** the system SHALL remove the channel from the approved direct match-tracking channels list, disable (`IsEnabled = false`) all active match-tracking destinations pointing to that channel so deliveries stop immediately, and reply with an ephemeral English confirmation

#### Scenario: Unregister a channel that is not registered
- **GIVEN** an authorized administrator executes `/server match-channel remove` for a channel that is not registered as an approved direct match-tracking channel
- **WHEN** the command is processed
- **THEN** the system SHALL reply with an ephemeral English notice stating that the channel was not registered

#### Scenario: List approved direct match-tracking channels
- **GIVEN** a guild has zero or more approved direct match-tracking channels
- **WHEN** an authorized administrator executes `/server match-channel list`
- **THEN** the system SHALL display an ephemeral English embed listing the registered channels (or an English notice when none are configured)

#### Scenario: Non-admin or DM invocation of match-channel commands
- **GIVEN** a user without `ManageGuild` or `Administrator` permissions in a guild, or a user invoking the command in Direct Messages
- **WHEN** the user attempts to execute `/server match-channel add`, `remove`, or `list`
- **THEN** the system SHALL reject the invocation with an English error stating that guild context and server management permissions are required

## MODIFIED Requirements

### Requirement: Enable and disable periodic TCG match tracking
The system SHALL allow users with a linked HoYoLAB account to enable or disable periodic TCG match tracking via `/tcg-track enable` and `/tcg-track disable` using English responses, seeding current recent matches silently as a baseline on activation.

#### Scenario: User enables match tracking with active account
- **GIVEN** a user has an active linked HoYoLAB account with match tracking disabled and two existing recent matches on HoYoLAB
- **WHEN** the user executes `/tcg-track enable`
- **THEN** the system SHALL enable match tracking for that account, record the current recent matches as an already-seen baseline without sending notifications or counting them into tracked statistics, ensure a DM notification destination is configured if no destination exists yet and DMs are reachable, and respond with an ephemeral confirmation embed in English

#### Scenario: User enables match tracking when DMs are disabled and no destination exists
- **GIVEN** a user has an active linked HoYoLAB account, no configured tracking destinations, and has Discord Direct Messages blocked
- **WHEN** the user executes `/tcg-track enable`
- **THEN** the system SHALL enable match tracking for the account and respond with an ephemeral English warning instructing the user to enable Direct Messages or subscribe to an approved server channel or thread via `/tcg-track subscribe`

#### Scenario: User disables match tracking
- **GIVEN** a user has match tracking enabled for their active HoYoLAB account
- **WHEN** the user executes `/tcg-track disable`
- **THEN** the system SHALL disable periodic match tracking for that account, preserve previously stored match records, and respond with an ephemeral English confirmation

#### Scenario: User invokes tracking toggle without linked account
- **GIVEN** a user has no active linked HoYoLAB account
- **WHEN** the user executes `/tcg-track enable` or `/tcg-track disable`
- **THEN** the system SHALL reject the request with an ephemeral English error directing the user to link an account via `/hoyolab list`

### Requirement: Manage match tracking notification destinations
The system SHALL allow users to subscribe, unsubscribe, and list match notification destinations in Direct Messages, approved server channels, or approved server threads via `/tcg-track subscribe`, `/tcg-track unsubscribe`, and `/tcg-track destinations` (with optional `channel` targeting) in English, enforcing approval rules and limiting thread management to the thread owner or an active subscriber in that thread.

#### Scenario: User subscribes in Direct Messages
- **GIVEN** a user executes `/tcg-track subscribe` inside a DM channel without specifying a `channel` parameter for their linked HoYoLAB account with tracking enabled
- **WHEN** the bot can resolve the user's DM channel
- **THEN** the system SHALL register the DM channel as an active match-tracking destination and reply with an ephemeral English confirmation

#### Scenario: User subscribes in an approved direct match-tracking channel
- **GIVEN** a guild text channel is registered as an approved direct match-tracking channel and a user has match tracking enabled on their linked HoYoLAB account
- **WHEN** the user executes `/tcg-track subscribe` inside that channel (or from another channel in the same guild with `channel` set to that approved channel)
- **THEN** the system SHALL register that guild channel as an active direct channel destination for the user's account and reply with an ephemeral English confirmation

#### Scenario: User unsubscribes their own account from a direct match-tracking channel
- **GIVEN** a user has an active match-tracking subscription for their HoYoLAB account in an approved direct server channel
- **WHEN** the user executes `/tcg-track unsubscribe` inside that channel (or from another channel in the same guild with `channel` set to that channel)
- **THEN** the system SHALL remove only that user's matching account subscription from that channel without affecting other users' subscriptions in the same channel and reply with an ephemeral English confirmation

#### Scenario: User specifies channel parameter in Direct Messages
- **GIVEN** a user executes `/tcg-track subscribe` or `/tcg-track unsubscribe` inside a Direct Message channel while specifying a `channel` argument
- **WHEN** the command is processed
- **THEN** the system SHALL reject the request with an ephemeral English error stating that specifying a target channel is only supported inside a server

#### Scenario: Thread owner subscribes in an approved report thread
- **GIVEN** a user is the owner of a Discord thread whose parent channel is registered as an approved report channel and has match tracking enabled on their linked account
- **WHEN** the user executes `/tcg-track subscribe` inside that thread (or with `channel` targeting that thread in the same guild)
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
- **WHEN** the user executes `/tcg-track subscribe` or `/tcg-track unsubscribe` targeting the thread
- **THEN** the system SHALL deny the action with an ephemeral English permission error

#### Scenario: User with disabled daily report subscription and no match-tracking subscription attempts to subscribe in a bot-created thread
- **GIVEN** a user is not the Discord owner of a thread, has no active match-tracking subscription in that thread, and only has a disabled daily-report subscription (`IsEnabled = false`) in that thread
- **WHEN** the user executes `/tcg-track subscribe` or `/tcg-track unsubscribe` inside that thread
- **THEN** the system SHALL deny the action with an ephemeral English permission error

#### Scenario: User attempts to subscribe in an unapproved thread or non-thread guild channel
- **GIVEN** a user executes `/tcg-track subscribe` targeting a non-thread server channel not registered via `/server match-channel add`, or a thread whose parent channel is not approved
- **WHEN** the command is processed
- **THEN** the system SHALL reject the subscription with an ephemeral English message explaining that server match tracking requires an approved match-tracking channel, a thread under an approved report channel, or Direct Messages

#### Scenario: User lists active destinations
- **GIVEN** a user has match-tracking subscriptions in Direct Messages, approved direct server channels, and/or server threads
- **WHEN** the user executes `/tcg-track destinations`
- **THEN** the system SHALL display an ephemeral English embed categorizing active destinations by Direct Messages, Server Channels, and Server Threads with each subscribed account UID and destination reference
