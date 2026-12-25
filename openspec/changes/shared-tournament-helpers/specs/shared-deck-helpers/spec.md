## ADDED Requirements

### Requirement: Shared `DeckImageCreatorCollection` in `GitcgSkia`
The system SHALL expose `DeckImageCreatorCollection` from `GitcgSkia` and register it inside `AddGitcgSkia()` so both `GitcgNetCord.MainApp` and `GitcgNetCord.Tournament` resolve the three SkiaSharp deck renderers (`Simplest`, `GameBackground`, `Genshincards`) without referencing `MainApp`.

#### Scenario: Resolving `DeckImageCreatorCollection` from `AddGitcgSkia()`
- **WHEN** a host service registers `AddGitcgSkia()` (without calling `MainApp` service extensions)
- **THEN** resolving `DeckImageCreatorCollection` from the DI container succeeds and exposes non-null `Simplest`, `GameBackground`, and `Genshincards` creators.

#### Scenario: Zero rendering regressions in `MainApp`
- **WHEN** `MainApp` renders a deck via slash command, cardcode handler, dashboard, deck selector, or deck editor
- **THEN** it uses `GitcgSkia.ImageCreators.Deck.DeckImageCreatorCollection` with identical image output and deterministic stream disposal.

### Requirement: Shared `CopySharingCodeComponentInteraction` in `GitcgNetCord.Core`
The system SHALL expose `CopySharingCodeComponentInteraction` from `GitcgNetCord.Core` with the unchanged custom ID prefix `copy-sharing-code`, ephemeral response behavior, and optional button label override so `MainApp` remains English while `GitcgNetCord.Tournament` can display localized Vietnamese button text.

#### Scenario: Existing `MainApp` button custom ID and English label remain intact
- **WHEN** `MainApp` calls `CreateCopySharingCodeButton(sharingCode)` with no label override
- **THEN** the generated button has `customId = "copy-sharing-code:<sharingCode>"` and English label `"Copy sharing code"`.

#### Scenario: Tournament bot creates Vietnamese copy button
- **WHEN** `GitcgNetCord.Tournament` calls `CreateCopySharingCodeButton(sharingCode, label: "Sao chép mã bộ bài")`
- **THEN** the generated button preserves `customId = "copy-sharing-code:<sharingCode>"` and uses the supplied Vietnamese label.

#### Scenario: Button click responds ephemerally with raw sharing code
- **WHEN** any authorized user in a guild or DM clicks an existing or newly created `copy-sharing-code:<sharingCode>` button
- **THEN** the interaction replies ephemerally with the exact sharing code without mutating guild state or leaking it publicly.

### Requirement: Repository language exception for standalone tournament bot
The repository guidelines (`AGENTS.md` and `openspec/config.yaml`) SHALL explicitly preserve English-only user-facing Discord text for `MainApp` while allowing the standalone `GitcgNetCord.Tournament` bot to use Vietnamese.

#### Scenario: Applying language policy per service
- **WHEN** a contributor adds or reviews Discord bot messages
- **THEN** `MainApp` messages remain strictly English, whereas `GitcgNetCord.Tournament` messages use Vietnamese (and its Web UI defaults to Vietnamese with a `VI / EN` toggle).
