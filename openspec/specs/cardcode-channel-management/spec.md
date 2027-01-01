# Cardcode Channel Management Specification

## Purpose

Enables Discord server administrators to configure and manage channels where Genius Invokation TCG card codes are recognized and decoded automatically.

## Requirements

### Requirement: Register Card Code Channel
The system SHALL provide a `/server cardcode add` command to register a Discord channel for card code decoding within the current server, optionally setting the deck visual style.

#### Scenario: Register current channel with default settings
- **WHEN** an authorized user executes `/server cardcode add` without parameters
- **THEN** the system registers the current channel with `ImageGameBackground` decode style and sends an ephemeral confirmation message

#### Scenario: Register specific channel and custom decode style
- **WHEN** an authorized user executes `/server cardcode add` providing a target channel and a decode type
- **THEN** the system stores the specified channel ID, guild ID, and decode type, confirming completion ephemerally

#### Scenario: Update an existing registered channel
- **WHEN** an authorized user executes `/server cardcode add` for a channel that is already registered
- **THEN** the system updates the channel's decode type to the new selection and confirms the update

### Requirement: Unregister Card Code Channel
The system SHALL provide a `/server cardcode remove` command to unregister a channel so that card codes posted in it are no longer processed.

#### Scenario: Unregister an active channel
- **WHEN** an authorized user executes `/server cardcode remove` for a registered channel
- **THEN** the system removes the channel from the database and confirms deletion ephemerally

#### Scenario: Unregister a channel that is not registered
- **WHEN** an authorized user executes `/server cardcode remove` for an unregistered channel
- **THEN** the system informs the user ephemerally that the channel was not registered

### Requirement: List Registered Card Code Channels
The system SHALL allow authorized users to view all card code channels configured for the current Discord server via `/server cardcode list`.

#### Scenario: List when channels are registered
- **WHEN** an authorized user executes `/server cardcode list` on a server with registered channels
- **THEN** the system displays an ephemeral embed listing each registered channel and its configured decode style

#### Scenario: List when no channels are registered
- **WHEN** an authorized user executes `/server cardcode list` on a server with no registered channels
- **THEN** the system replies ephemerally indicating that no channels are currently configured for card code processing

### Requirement: Permission and Context Restrictions
The system SHALL restrict execution of card code channel management commands to guild environments and users holding guild management (`ManageGuild`) or administrator privileges.

#### Scenario: Execution outside a guild
- **WHEN** a user attempts to execute `/server cardcode` commands in direct messages
- **THEN** Discord rejects the execution because the command is restricted to guild contexts

#### Scenario: Execution without ManageChannels permission
- **WHEN** a user without `ManageGuild` permission attempts to invoke `/server cardcode`
- **THEN** Discord prevents invocation based on default guild user permission restrictions and the system rejects invocation

### Requirement: Automatic deck image scanning in registered cardcode channels
The system SHALL automatically scan supported image attachments posted in a registered `DiscordCardCodeChannel` (or a thread whose parent is a registered `DiscordCardCodeChannel`) when the message content and forwarded snapshots contain no valid 68-character sharing code.

#### Scenario: Message contains a valid 68-character sharing code and an image
- **WHEN** a user posts both a valid 68-character sharing code and an image attachment in a registered cardcode channel
- **THEN** the system processes the text sharing code(s) as before and skips image scanning to avoid duplicate deck replies and unnecessary CPU usage.

#### Scenario: Message contains only an exported deck image in a registered cardcode channel
- **WHEN** a non-bot user posts a valid exported deck image attachment without any 68-character sharing code in a registered cardcode channel (or its child thread)
- **THEN** the system reacts with `🔍`, scans the image using the shared deck image scanner, replies with the configured `SharingDecodeType` rendered deck image using ComponentsV2, the 68-character sharing code, a copy-code button, and any low-confidence slot warnings in English, then swaps the reaction to `✅`.

#### Scenario: Message contains a non-deck image attachment in a registered cardcode channel
- **WHEN** a user posts a random screenshot or meme with an unsupported aspect ratio in a registered cardcode channel without text sharing codes
- **THEN** the system does not crash or emit a verbose stack trace; it reacts with `❌` without leaking native resources.

#### Scenario: Unregistered channel or bot message
- **WHEN** a bot sends an image or a user sends an image in a channel that is not registered as a `DiscordCardCodeChannel` (and whose thread parent is not registered)
- **THEN** the system ignores the message completely without downloading or scanning the attachment.

#### Scenario: Attachment exceeds safety limits
- **WHEN** a user posts an image attachment larger than 10 MB or with an unsupported MIME type in a registered cardcode channel
- **THEN** the system rejects scanning safely and leaves no orphaned reactions or unmanaged memory allocations.

