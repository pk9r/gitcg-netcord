## Context

This change lives on the dedicated event release branch **`tournament/star-cup-winter-moon`** (branched from `main`) and builds directly on the shared capabilities from:
- Issue #102 (`deck-image-scanner` on `dev`/`main`)
- Issue #101 (`tournament-platform-foundation` on `dev`/`main`)

The event (**Star Cup Open: Winter Moon**, *Hội Quán Đuôi Mèo*) consists of:
- **Stage 1: Nhánh Ngôi Sao (Star Bracket)** — Single Elimination (`Bo1` R1/R2/QF with 40-min deadline; Top 4 Play-in Semis/Final `Bo3` Swap + Armageddon).
- **Stage 2: Nhánh Kẻ Đổ Bộ (Challenger Bracket)** — Feeder bracket into Play-offs.
- **Stage 3: Play-off Chạm trán Teyvat (Teyvat Showdown)** — Double Elimination (`Bo3` Swap + Armageddon; Grand Final `GrandFinal_CrownBo5Bo7`).

## Goals / Non-Goals

**Goals:**
- Encode every Star Cup match state transition deterministically in pure, unit-testable C# ruleset classes (`StarCupRuleset`).
- Prevent manual deck-swap mistakes by automatically delivering copyable share codes and `GitcgSkia` images on all Swap games (Bo3 G2, Grand Final G3/G4/G6).
- Deliver broadcast-ready `1920x1080` OBS Overlay, Caster Room, and Producer Panel views synchronized in real time.

**Non-Goals:**
- Modifying `MainApp`, `MatchTracker`, or `InternalApi`.
- Hardcoding a single irreversible Armageddon Discord bidding UX before referees align — keep `AuctionMode = Manual | Interactive` configurable with `Manual` ready immediately.
- Reading live in-game HP/dice/round counts from HoYoLAB (HoYoLAB exposes post-match summaries only; live Armageddon round tracking is Producer-driven).

## Decisions

### 1. Grand Final Genius Crown State Machine
Model `GrandFinalCrownState` explicitly as an immutable value transition so every edge case is trivially unit-testable:
- Initial state: `UpperWins = 0`, `LowerWins = 0`, `CrownHolder = Upper`, `GameNumber = 1`, `IsMatchOver = false`.
- Before game starts:
  - If `UpperWins == 3 && LowerWins == 3` (`GameNumber == 7`): `Game7WinnerTakesAll = true` (Armageddon).
  - Else if `CrownHolder == Upper && UpperWins >= 2`: `CheckmateFor = Upper`.
  - Else if `CrownHolder == Lower && LowerWins >= 2`: `CheckmateFor = Lower`.
- On game completion (winner `W`):
  - Increment `W`'s win count.
  - If `Game7WinnerTakesAll`: match ends immediately (`Champion = W`).
  - Else if `CheckmateFor == W`: match ends immediately (`Champion = W`).
  - Else if `CrownHolder == Upper && LowerWins == 3`: transfer `CrownHolder = Lower` (Upper loses Crown; next game is Checkmate for Lower).
  - Else if `CrownHolder == Lower && UpperWins == 3`: transfer `CrownHolder = Upper` (pushes match to Game 7 at 3–3).
  - Advance `GameNumber`.

### 2. Fixed Deck Sequence Mapping
- **`Bo3_SwapArmageddon`:**
  - `G1`: Blind pick (1 of 2 submitted decks per player), revealed simultaneously.
  - `G2`: Swap `G1` decks (`A` plays `B.G1`, `B` plays `A.G1`).
  - `G3`: Armageddon (winner may submit optional `Deck3`, loser picks 1 of original 2).
- **`GrandFinal_CrownBo5Bo7`:**
  - `G1`: `D1 vs D1`
  - `G2`: `D2 vs D2`
  - `G3`: Swap `G1` (`A` plays `B.D1`, `B` plays `A.D1`)
  - `G4`: Swap `G2` (`A` plays `B.D2`, `B` plays `A.D2`)
  - `G5`: Free pick (1 of 2 submitted decks per player, blind reveal)
  - `G6`: Swap `G5` (`A` plays `B.G5`, `B` plays `A.G5`)
  - `G7`: Armageddon (same rules as Bo3 G3; straight winner-takes-all).

### 3. Swap Handoff & Deck Image Rendering
- Reuse `GitcgSkia`'s `DeckImageCreatorCollection` + `CopySharingCodeComponentInteraction` pattern to post the opponent's share code text, copy button, and PNG preview immediately when a Swap game initializes.
- Always dispose generated image streams (`await using`) right after Discord upload.

### 4. Armageddon Neutral Auction Model
- Store `TournamentArmageddonAuction`:
  - `AuctionMode` (`Manual` | `Interactive`)
  - `StartingRoundLimit` (default `15`)
  - `FirstBidderPlayerId` (player who went second in the previous game)
  - `WinnerPlayerId`, `BidRoundLimit`
  - `OptionalDeck3Code` (encrypted/hidden until reveal before game start)
  - `CurrentRoundLive` (stored in Redis live state for instant `+1 / -1 / Reset` broadcast updates)
- This lets referees finalize bidding manually from voice/chat immediately in MVP, while allowing interactive Discord bid buttons + 3-count timer to be plugged in later without schema breakage.

### 5. `Bo1_Timed40` Background Timer
- Persist `RoundDeadlineUtc` on `TournamentMatch` in `TournamentDbContext` so container restarts never lose timer state.
- A lightweight hosted worker polls upcoming deadlines (e.g., every 15s), tracks idempotent `Reminder10mSentAt` / `Reminder5mSentAt` / `OverdueEscalatedAt` timestamps in DB, posts English Discord reminders, and flags `Overdue` for referee action (never auto-DQs).

### 6. Broadcast UI Architecture (`1920x1080`)
- Fixed `1920x1080` logical OBS canvas (`aspect-ratio: 16/9`, CSS variables driven by `TournamentBranding` colors/logo).
- Separate Razor components:
  - `StarCupProducerPanel.razor` (requires `Producer` token)
  - `StarCupCasterRoom.razor` (requires `Caster` or `Producer` token; read-only controls when `Caster`)
  - `StarCupBroadcastOverlay.razor` (requires `ObsOverlay` token; `?cutout=true` toggles transparent video slot)
- State updates flow through `RedisTournamentStateBus` so Producer clicks, Discord updates, and live round counter increments propagate immediately to every connected screen.

## Risks / Trade-offs

- **[Risk] Game 7 Armageddon auction UX undecided before coding starts** -> *Mitigation:* Ship `AuctionMode = Manual` (referee enters winner + round limit in Discord/Producer Panel) behind a clean interface; add interactive button bidding in a focused follow-up PR once referees decide.
- **[Risk] Accidental double-increment on Armageddon round counter during fast live play** -> *Mitigation:* Provide `-1` and `Reset` right next to `+1` on Producer Panel with subtle visual highlight when `CurrentRound > BidRoundLimit`.
- **[Risk] Container restart during a 40-minute Bo1 round** -> *Mitigation:* Persist `RoundDeadlineUtc` and sent-reminder flags in PostgreSQL so notifications stay idempotent and accurate across restarts.

## Open Questions

- Confirm final UX for interactive Armageddon reverse auction in Discord (button decrement + resetting 3-count timer vs pass/lock buttons) after referee alignment.
- Confirm official Star Cup Open: Winter Moon logo asset, hex color palette, and sponsor/credit lower-third text to seed default `TournamentBranding`.
