# application-emoji-management Specification

## Purpose

Manages synchronization of Genshin Impact Genius Invokation TCG role and system icons to Discord Application Emojis, ensuring immediate cache visibility, rate-limit safety, resilient emoji resolution, and clear operator documentation.

## Requirements

### Requirement: Synchronize missing TCG emojis with bounded concurrency
The system SHALL synchronize missing HoYoLAB TCG character role icons and system icon mappings to Discord Application Emojis via `/update-emojis` using bounded concurrency and English status responses, skipping emojis that already exist.

#### Scenario: Only missing emojis are uploaded
- **WHEN** an authorized operator invokes `/update-emojis` while some character or system emojis already exist on the Discord application
- **THEN** the system skips existing emojis without re-uploading them, uploads only missing emojis with bounded concurrency, and replies in English confirming completion

#### Scenario: No new emojis are missing
- **WHEN** an authorized operator invokes `/update-emojis` and all HoYoLAB character roles and system icons already exist on the Discord application
- **THEN** the system performs zero emoji creation requests and replies in English confirming that emojis are up to date with no new uploads

### Requirement: Deduplicate emoji names before uploading
The system SHALL deduplicate target emoji names across all icon sources before creating Discord Application Emojis so that multiple source URLs sharing the same emoji name produce at most one emoji on Discord.

#### Scenario: Multiple URLs map to the same emoji name on a clean application
- **WHEN** an authorized operator runs `/update-emojis` on a Discord application that does not yet contain `"aligned"` while multiple source URLs map to `"aligned"`
- **THEN** the system creates only one `"aligned"` application emoji and does not issue concurrent duplicate creation requests for that name

### Requirement: Bound completion response within Discord message limits
The system SHALL format the `/update-emojis` completion message in English so that the response never exceeds Discord's 2,000-character message limit regardless of how many emojis were newly created.

#### Scenario: Large batch of emojis created on first setup
- **WHEN** `/update-emojis` creates a large batch of new emojis whose combined mentions would exceed 2,000 characters
- **THEN** the system truncates or summarizes the rendered emoji list in English with a total created count so the interaction response succeeds within Discord's 2,000-character limit

### Requirement: Invalidate shared emoji and card-role caches after synchronization
The system SHALL invalidate the shared application emoji cache and HoYoLAB card-role metadata caches upon completing `/update-emojis` so subsequent match notifications, match history/statistics queries, and daily reports immediately resolve newly uploaded emojis.

#### Scenario: New match notification immediately after emoji sync
- **WHEN** `/update-emojis` finishes uploading a new character's emoji and a match notification or daily report for that character is generated immediately afterward
- **THEN** the newly generated embed displays the new character's Discord emoji instead of `:question:` or a blank prefix without waiting for the 1-hour cache expiration

#### Scenario: Previously posted messages remain unchanged
- **WHEN** `/update-emojis` finishes after an earlier Discord message was already posted with literal `:question:` text
- **THEN** the system does not retroactively edit previously posted Discord messages, while interactive updates on tracked matches with valid stored card IDs resolve the newly cached emoji

### Requirement: Resilient application emoji lookup across bot commands
The system SHALL look up Discord Application Emojis defensively using fallback behavior when an expected emoji name is missing or when duplicate emoji names exist on Discord, instead of throwing unhandled exceptions.

#### Scenario: Lookup when a new character emoji has not been synced yet
- **WHEN** a user invokes a deck lookup, card lookup, match replay, or card-code decoding command for a character whose emoji is absent from the Discord application
- **THEN** the system falls back gracefully (using `:question:` or omitting the optional emoji) instead of failing with a missing-key exception

#### Scenario: Duplicate emoji names already exist on Discord
- **WHEN** the Discord application already contains multiple emojis sharing the same name and the bot builds its emoji lookup map
- **THEN** the system resolves a single entry per emoji name deterministically without crashing with a duplicate-key exception

### Requirement: Restrict emoji synchronization to authorized bot operators
The system SHALL restrict `/update-emojis` execution to authorized bot operators, permitting the Discord application owner (or team members) as well as any configured operator roles or user IDs, and rejecting unauthorized users in English.

#### Scenario: Application owner runs sync in a guild or DM
- **WHEN** the Discord application owner executes `/update-emojis` in either a guild channel or Direct Message
- **THEN** the system authorizes the request and executes emoji synchronization

#### Scenario: Configured developer role member runs sync in a guild
- **WHEN** a guild member holding an authorized developer/operator role executes `/update-emojis` in a guild
- **THEN** the system authorizes the request and executes emoji synchronization

#### Scenario: Unauthorized user attempts to run sync
- **WHEN** a user who is neither the application owner/team member nor a holder of an authorized operator role or user ID executes `/update-emojis`
- **THEN** the system denies execution with an English authorization error message without modifying application emojis

### Requirement: Document emoji synchronization in deployment and project guides
The system documentation SHALL instruct operators and self-hosters in English to run `/update-emojis` after initial bot deployment and after new Genshin Impact TCG character releases, including authorization requirements, cache behavior, and rate-limit expectations.

#### Scenario: Self-hoster follows deployment documentation
- **WHEN** an operator reads the self-hosting and repository setup documentation
- **THEN** the documentation clearly explains who can run `/update-emojis`, when to run it (initial setup and new character patches), and why previously posted `:question:` messages are not retroactively updated
