## ADDED Requirements

### Requirement: Swappable screen-share provider with VDO.Ninja implementation
The system SHALL abstract live game-window screen sharing behind an `ILiveStreamEmbedProvider` interface and provide a default VDO.Ninja `<iframe>` implementation supporting both embedded video mode and transparent cutout mode (for OBS native game capture).

#### Scenario: Caster Room loads embedded VDO.Ninja feed
- **WHEN** a commentator opens the Caster Room with a valid Caster token
- **THEN** the page renders the VDO.Ninja viewer `<iframe>` with appropriate permissions (`display-capture; camera; microphone; autoplay; fullscreen`) alongside live match information.

#### Scenario: OBS Overlay toggles transparent cutout mode
- **WHEN** the OBS Broadcast Overlay URL specifies cutout/transparent mode
- **THEN** the overlay hides the embedded video `<iframe>` and renders a transparent background region so OBS can composite the raw game capture underneath.

#### Scenario: Swapping provider implementation
- **WHEN** a future tournament configures an alternative `ILiveStreamEmbedProvider` (e.g., LiveKit)
- **THEN** Caster Room and Broadcast Overlay components consume the provider contract without rewriting match-state or overlay layout logic.

### Requirement: Redis-backed scoped access tokens
The system SHALL protect Producer, Caster, and OBS Overlay routes using cryptographically random, Redis-backed scoped tokens stored under `gitcg:tournament:auth:*`, structured behind an authorization interface compatible with future Discord OAuth2 integration.

#### Scenario: Producer token grants control actions
- **WHEN** a client accesses the Producer Panel with a valid Producer token
- **THEN** the server authorizes featured-match switching, live score/round overrides, branding edits, and archival triggers.

#### Scenario: Caster token blocks mutating actions
- **WHEN** a client holding only a Caster token attempts to invoke a Producer state-mutation handler or endpoint
- **THEN** the server rejects the mutation as unauthorized while allowing read-only live viewing and local/non-destructive caster notes.

#### Scenario: Expired or revoked token
- **WHEN** a client accesses any web route with a missing, invalid, expired, or revoked token (e.g., after tournament archival grace period)
- **THEN** the page denies access cleanly without leaking match/deck secrets or internal stack traces.

#### Scenario: OBS Overlay secret URL requires no interactive login
- **WHEN** OBS Studio opens the Broadcast Overlay URL containing a valid OBS overlay token
- **THEN** the overlay renders the `1920x1080` live scene directly without requiring login prompts or exposing Producer controls.

### Requirement: Real-time two-way Bot and Web state synchronization
The system SHALL synchronize live match state (featured match, score, active game, active/banned/won decks, round counter, notes, and branding) in real time between the Discord Bot, `TournamentDbContext`, Redis pub-sub (`gitcg:tournament:events:*`), and connected Blazor Interactive Server clients.

#### Scenario: Bot match update propagates to live web views
- **WHEN** a Discord match interaction updates deck submissions, game winners, or match status
- **THEN** the service persists the update to `TournamentDbContext`, publishes a lightweight state event on Redis pub-sub, and refreshes subscribed Producer, Caster, and OBS Overlay views immediately.

#### Scenario: Producer live override propagates cleanly
- **WHEN** an authorized Producer changes the featured match, updates the live round counter, or edits overlay notes/branding
- **THEN** all connected Caster Room and OBS Overlay sessions reflect the update immediately without a browser refresh.

### Requirement: Bilingual web UI support
The tournament web application SHALL support Vietnamese as the primary broadcast language with optional English switching (`VI`/`EN`) for labels, statuses, and overlay text. The standalone `GitcgNetCord.Tournament` Discord bot SHALL also use Vietnamese for user-facing interactions (explicit exception to `MainApp`'s English-only rule; see PR #107).

#### Scenario: Switching overlay language
- **WHEN** the Producer toggles display language between `VI` and `EN`
- **THEN** static UI chrome and status labels update accordingly across Caster Room and OBS Overlay views without altering card proper names unexpectedly.
