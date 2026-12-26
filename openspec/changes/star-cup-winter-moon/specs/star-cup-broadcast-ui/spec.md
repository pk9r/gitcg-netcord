## ADDED Requirements

### Requirement: OBS Broadcast Overlay (2560x1440 unified frame, 1920x1200 game slot) layout and modes
The system SHALL provide a single unified `2560x1440` (16:9) Broadcast Overlay view with zero black areas built with `Microsoft.FluentUI.AspNetCore.Components` 5.1.0 tailored for Star Cup Open: Winter Moon, defaulting to Vietnamese (`VI`) with an English (`EN`) toggle, reserving an unobstructed `1920x1200` (native `16:10`) game slot supporting both embedded VDO.Ninja (`cleanoutput=1&transparent=1`) and transparent cutout mode (`?cutout=true` for OBS native game capture).

#### Scenario: Rendering core broadcast elements
- **WHEN** OBS Studio opens the Broadcast Overlay URL with a valid OBS overlay token (or a developer runs the mock-state preview harness) and an active featured match
- **THEN** the overlay displays the `640x1440` left rail (player avatar rings, star win-pips, community crest, match status / Armageddon HUD, or vertical Deck Sheet when toggled), `1920x96` top bar (event logo/title, round, timer), unobstructed `1920x1200` game slot over a Winter Moon backdrop, and `1920x144` bottom single-row ticker + `G1–G7` sequence chips using Vietnamese labels by default.

#### Scenario: Pre-match reveal of both decks on overlay
- **WHEN** both players confirm both initial decks before a match starts
- **THEN** the overlay can display both players' 2 decks immediately (while keeping Game 1's blind pick and any Armageddon optional Deck 3 hidden until revealed).

#### Scenario: Genius Crown, Checkmate, and Sudden Death badges in Grand Final
- **WHEN** the featured match uses `GrandFinal_CrownBo5Bo7` and is in Games 1–6
- **THEN** the overlay displays the **Genius Crown** icon on the current Crown holder and a high-visibility **"VÁN CHIẾU TƯỚNG" / "CHECKMATE"** badge whenever either player is in a Checkmate Game state.
- **AND WHEN** the match reaches **Game 7 (3–3)**
- **THEN** the overlay hides the Checkmate badge and displays a **`SUDDEN DEATH / WINNER TAKES ALL`** indicator so viewers are not misled by Crown rules.

#### Scenario: Live Armageddon round counter display
- **WHEN** the featured match is in an Armageddon game (Bo3 G3 or Grand Final G7)
- **THEN** the overlay displays the winning bidder, the target bid round limit, and the live current round counter updated in real time from the Producer Panel (highlighting warning/exceeded state if `CurrentRound > BidRoundLimit`).

### Requirement: Commentator Caster Room
The system SHALL provide a Caster Room view for commentators holding a valid Caster token showing the live VDO.Ninja screen share, full deck slots, expandable detailed card lists for active decks, Crown/Checkmate/Sudden Death/Armageddon indicators, and read-only match metadata with caster notes.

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
- **THEN** state updates (in-memory in prototype mode; Redis in live mode) and both the Caster Room and OBS Broadcast Overlay reflect the new round number immediately without browser reload.

#### Scenario: Producer switches featured match or toggles overlay elements
- **WHEN** the Producer selects another match from the stage, toggles the card list popup on OBS, edits the lower-third note, or switches display language (`VI` / `EN`)
- **THEN** all connected Caster Room and OBS Overlay circuits update immediately.

#### Scenario: Producer customizes event branding
- **WHEN** the Producer updates tournament title, primary/accent colors, or logo asset URL (defaulting to placeholder CSS variables until official Winter Moon assets are finalized)
- **THEN** the updated branding persists in `TournamentDbContext` (`TournamentBranding`) when integrated with #105 and updates the live overlay theme for reuse in future seasons.
