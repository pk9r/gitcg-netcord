## ADDED Requirements

### Requirement: OBS Broadcast Overlay (1920x1080) layout and modes
The system SHALL provide a `1920x1080` Broadcast Overlay view tailored for Star Cup Open: Winter Moon supporting both embedded VDO.Ninja game feed mode and transparent cutout mode (for OBS native game capture).

#### Scenario: Rendering core broadcast elements
- **WHEN** OBS Studio opens the Broadcast Overlay URL with a valid OBS overlay token and an active featured match
- **THEN** the overlay displays the scorebar (player names, avatar/UID, series score, round/stage name, event logo), each player's deck slots (3 character icons per deck with status: `Banned` / `Won` / `Active` / `Remaining`), optional card list popup, and timer/lower-third area.

#### Scenario: Genius Crown and Checkmate badges in Grand Final
- **WHEN** the featured match uses `GrandFinal_CrownBo5Bo7`
- **THEN** the overlay displays the **Genius Crown** icon on the current Crown holder and a high-visibility **"VÁN CHIẾU TƯỚNG" / "CHECKMATE"** badge whenever either player is in a Checkmate Game state (and switches to a winner-takes-all indicator in Game 7 at 3–3).

#### Scenario: Live Armageddon round counter display
- **WHEN** the featured match is in an Armageddon game (Bo3 G3 or Grand Final G7)
- **THEN** the overlay displays the winning bidder, the target bid round limit, and the live current round counter updated in real time from the Producer Panel (highlighting warning/exceeded state if `CurrentRound > BidRoundLimit`).

### Requirement: Commentator Caster Room
The system SHALL provide a Caster Room view for commentators holding a valid Caster token showing the live VDO.Ninja screen share, full deck slots, expandable detailed card lists for active decks, Crown/Checkmate/Armageddon indicators, and read-only match metadata with caster notes.

#### Scenario: Caster inspects active deck card list
- **WHEN** a commentator expands a player's active deck slot inside the Caster Room
- **THEN** the page displays all 3 role cards and 30 action cards without affecting the OBS Broadcast Overlay unless the Producer toggles card-list display on OBS.

#### Scenario: Caster cannot mutate official score or live round
- **WHEN** a user with only a Caster token views the Caster Room
- **THEN** score mutation, Crown override, round-counter controls, and branding settings are hidden and rejected server-side if called directly.

### Requirement: Producer Panel live controls and reusable branding
The system SHALL provide a Producer Panel view accessible only with a valid Producer token allowing instant live control over the broadcast state and reusable tournament branding.

#### Scenario: Producer drives Armageddon round counter
- **WHEN** an authorized Producer clicks `+1`, `-1`, or `Reset` on the Armageddon live round counter (or edits the bid limit)
- **THEN** Redis state updates and both the Caster Room and OBS Broadcast Overlay reflect the new round number immediately without browser reload.

#### Scenario: Producer switches featured match or toggles overlay elements
- **WHEN** the Producer selects another match from the stage, toggles the card list popup on OBS, edits the lower-third note, or switches display language (`VI` / `EN`)
- **THEN** all connected Caster Room and OBS Overlay circuits update immediately.

#### Scenario: Producer customizes event branding
- **WHEN** the Producer updates tournament title, primary/accent colors, or logo asset URL
- **THEN** the updated branding persists in `TournamentDbContext` (`TournamentBranding`) and updates the live overlay theme for reuse in future seasons.
