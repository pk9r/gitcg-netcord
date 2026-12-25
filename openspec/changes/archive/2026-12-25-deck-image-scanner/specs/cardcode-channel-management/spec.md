## ADDED Requirements

### Requirement: Automatic deck image scanning in registered cardcode channels
The system SHALL automatically scan supported image attachments posted in a registered `DiscordCardCodeChannel` (or a thread whose parent is a registered `DiscordCardCodeChannel`) when the message content and forwarded snapshots contain no valid 68-character sharing code.

#### Scenario: Message contains a valid 68-character sharing code and an image
- **WHEN** a user posts both a valid 68-character sharing code and an image attachment in a registered cardcode channel
- **THEN** the system processes the text sharing code(s) as before and skips image scanning to avoid duplicate deck replies and unnecessary CPU usage.

#### Scenario: Message contains only an exported deck image in a registered cardcode channel
- **WHEN** a non-bot user posts a valid exported deck image attachment without any 68-character sharing code in a registered cardcode channel (or its child thread)
- **THEN** the system reacts with `🔍`, scans the image using the shared deck image scanner, replies with the configured `SharingDecodeType` rendered deck image, the 68-character sharing code, a copy-code button, and any low-confidence slot warnings in English, then swaps the reaction to `✅`.

#### Scenario: Message contains a non-deck image attachment in a registered cardcode channel
- **WHEN** a user posts a random screenshot or meme with an unsupported aspect ratio in a registered cardcode channel without text sharing codes
- **THEN** the system does not crash or emit a verbose stack trace; it reacts with `❌` (or skips gracefully according to channel configuration) without leaking native resources.

#### Scenario: Unregistered channel or bot message
- **WHEN** a bot sends an image or a user sends an image in a channel that is not registered as a `DiscordCardCodeChannel` (and whose thread parent is not registered)
- **THEN** the system ignores the message completely without downloading or scanning the attachment.

#### Scenario: Attachment exceeds safety limits
- **WHEN** a user posts an image attachment larger than 10 MB or with an unsupported MIME type in a registered cardcode channel
- **THEN** the system rejects scanning safely and leaves no orphaned reactions or unmanaged memory allocations.
