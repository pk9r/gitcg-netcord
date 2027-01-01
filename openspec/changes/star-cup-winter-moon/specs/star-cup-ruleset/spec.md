## ADDED Requirements

### Requirement: Bo1 timed round preset (40-minute deadline)
The system SHALL implement the `Bo1_Timed40` ruleset for Star Bracket Rounds 1, 2, and Quarterfinals with a 40-minute result submission deadline, automated Vietnamese warning pings, and referee escalation without automatic disqualification.

#### Scenario: Reminder pings before deadline
- **WHEN** an active `Bo1_Timed40` match has not reported a confirmed result at 10 minutes remaining and 5 minutes remaining
- **THEN** the bot posts reminder pings to both players inside the match room in Vietnamese.

#### Scenario: Deadline expires without confirmed result
- **WHEN** 40 minutes elapse with no confirmed match result
- **THEN** the system marks the match `Overdue`, notifies the referee role inside the match room and organizer log channel in Vietnamese, and does **not** automatically disqualify either player.

#### Scenario: Match result confirmed before deadline
- **WHEN** a player reports the winner and the opponent confirms (or a referee overrides) before 40 minutes
- **THEN** the timer is cancelled, the match completes, and step-1 room cleanup runs cleanly.

### Requirement: Deck submission via sharing code or exported image with confirmation
The system SHALL allow tournament players to submit decks using either a 68-character sharing code or an in-game exported deck image (via the shared Deck Image Scanner from #102), displaying a rendered preview and requiring explicit confirmation before locking the submission.

#### Scenario: Player submits deck by exported image
- **WHEN** a player uploads a valid exported deck image during deck submission (initial 2 decks or optional Armageddon 3rd deck)
- **THEN** the bot scans the image, displays the `GitcgSkia` rendered deck image, the encoded 68-character sharing code, and any low-confidence slot warnings ephemerally in Vietnamese, and locks the deck only after the player clicks **Confirm / Xác nhận**.

#### Scenario: Submission rejected on illegal deck
- **WHEN** a submitted sharing code fails playable validation (not 3 role + 30 action cards)
- **THEN** the bot rejects locking the deck with a Vietnamese explanation and allows resubmission before match start. *(Note: duplicate deck / duplicate character restrictions are tracked as an open question pending Battlefy rule verification.)*

#### Scenario: Pre-match reveal of both initial decks
- **WHEN** only one player has submitted and confirmed their 2 initial decks
- **THEN** the opponent, Caster Room, and OBS Overlay cannot view those deck codes or images yet.
- **AND WHEN** **both** players have confirmed their 2 initial decks
- **THEN** both players' 2 decks are revealed simultaneously pre-match to the opponent, Caster Room, and OBS Overlay.

### Requirement: Bo3 Deck-Swap and Armageddon ruleset
The system SHALL implement `Bo3_SwapArmageddon` for Play-in and Play-off matches using 2 submitted decks per player (revealed pre-match once both confirm), blind Game 1 selection, automatic Game 2 Swap deck delivery, and Game 3 Armageddon reverse auction state tracking.

#### Scenario: Game 1 blind pick after pre-match deck reveal
- **WHEN** both players' 2 decks have been revealed pre-match and Game 1 begins
- **THEN** each player privately selects 1 of their 2 revealed decks, and the bot reveals both Game 1 picks simultaneously once both lock in.

#### Scenario: Game 2 automatic Swap handoff
- **WHEN** Game 1 concludes in a `Bo3_SwapArmageddon` match
- **THEN** the bot swaps each player's Game 1 deck to the opponent for Game 2 and automatically posts the opponent's 68-character sharing code (with a shared Vietnamese copy button from `GitcgNetCord.Core`) plus the `GitcgSkia` rendered deck image inside the match room.

#### Scenario: Entering Game 3 Armageddon (`Manual`-first neutral auction mode)
- **WHEN** the match reaches a 1–1 tie and advances to Game 3 Armageddon
- **THEN** the system initializes the Armageddon auction starting at 15 rounds (allowing the referee/players to manually select `FirstBidderPlayerId`, since HoYoLAB does not expose live turn order) and defaults to `AuctionMode = Manual` (referee enters winning bidder + bid round limit), while keeping the model compatible with a future `Interactive` mode.

#### Scenario: Optional 3rd deck for Armageddon auction winner remains hidden until start
- **WHEN** the Armageddon auction concludes with a winner and bid round limit
- **THEN** the auction winner may submit an optional 3rd deck privately (kept hidden from the opponent and public broadcast views until revealed right before Game 3 starts), while the auction loser is restricted to choosing one of their 2 originally submitted decks.

#### Scenario: Armageddon winner exceeds bid round limit
- **WHEN** the referee or match report records that the Armageddon auction winner exceeded their bid round limit
- **THEN** the system awards Game 3 and the match to the opponent regardless of in-game board state.

### Requirement: Grand Final Hybrid Bo5/Bo7 (Genius Crown, Checkmate Game, and Sudden Death G7)
The system SHALL implement `GrandFinal_CrownBo5Bo7` with the fixed 7-game deck sequence (`G1: D1 vs D1`, `G2: D2 vs D2`, `G3: Swap G1`, `G4: Swap G2`, `G5: Free pick`, `G6: Swap G5`, `G7: Armageddon`), **Genius Crown** ownership, **Checkmate Game** detection, and **Sudden Death / Winner-Takes-All Game 7**.

#### Scenario: Initial Crown holder and Checkmate win condition
- **WHEN** the Grand Final starts
- **THEN** the Upper Bracket champion holds the **Genius Crown** (`CrownHolder = Upper`), and any game (G1–G6) played while the Crown holder already has `>= 2` wins is marked as a **Checkmate Game** for that player; winning that game ends the match immediately.

#### Scenario: Lower Bracket champion steals the Crown at 3 wins
- **WHEN** the Lower Bracket champion reaches 3 wins before the Upper Bracket champion wins a Checkmate Game (e.g., 3–0, 3–1, or 3–2)
- **THEN** the Crown transfers to the Lower Bracket champion (stripping Upper's Crown), and the next game becomes a **Checkmate Game** for the Lower Bracket champion (since they hold the Crown and have `>= 2` wins).

#### Scenario: Upper Bracket champion reclaims the Crown at 3–3
- **WHEN** the Lower Bracket champion holds the Crown at 3 wins and the Upper Bracket champion wins their 3rd game (3–3)
- **THEN** the Crown transfers back to the Upper Bracket champion in the state record and the match advances to **Game 7 (Armageddon)** flagged with `Game7WinnerTakesAll = true` and `CheckmateFor = null`.

#### Scenario: Game 7 Armageddon (3–3) is Sudden Death / Winner-Takes-All
- **WHEN** the Grand Final enters Game 7 at 3–3
- **THEN** whoever wins Game 7 (or whose opponent exceeds the Armageddon bid round limit) is immediately crowned champion with no additional Crown hurdle.

#### Scenario: Fixed deck sequence enforcement
- **WHEN** each Grand Final game starts (G1 through G6)
- **THEN** the system enforces the prescribed deck pair (`D1vD1`, `D2vD2`, `Swap G1`, `Swap G2`, `Free`, `Swap G5`) and automatically posts copyable share codes (with Vietnamese copy button) + `GitcgSkia` images on all Swap games (G3, G4, G6).

### Requirement: Permission restrictions and Vietnamese bot responses on match actions
The system SHALL restrict deck edits, pick confirmation, and referee overrides strictly to match participants, assigned referees, or guild administrators inside the guild context, returning user-facing messages in Vietnamese (standalone tournament bot exception to `MainApp`'s English-only rule).

#### Scenario: Non-participant attempts to submit a deck or report a win
- **WHEN** a guild member who is neither a player in that match nor an authorized referee clicks deck submit, pick, or score report controls
- **THEN** the bot rejects the interaction ephemerally in Vietnamese without mutating match state.

#### Scenario: Player attempts to override Armageddon auction or overdue status
- **WHEN** a regular match participant attempts a referee-only override (auction override, overdue DQ/resolution, Crown override)
- **THEN** the bot rejects the action ephemerally in Vietnamese and requires the referee or guild admin role.
