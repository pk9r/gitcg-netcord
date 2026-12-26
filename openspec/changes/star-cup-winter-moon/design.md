## Context

This change lives on the dedicated event release branch **`tournament/star-cup-winter-moon`** (branched from `main`) and builds on:
- **PR #107** (`shared-tournament-helpers` on `dev`): moves `DeckImageCreatorCollection` into `GitcgSkia` and `CopySharingCodeComponentInteraction` into `GitcgNetCord.Core` (with optional localized button label), and documents the Vietnamese-language exception for `GitcgNetCord.Tournament`.
- **PR #105 / Issue #101** (`tournament-platform-foundation` on `dev`/`main`).
- **PR #104 / Issue #102** (`deck-image-scanner` on `dev`/`main`).

The event (**Star Cup Open: Winter Moon**, *Hội Quán Đuôi Mèo*) consists of:
- **Stage 1: Nhánh Ngôi Sao (Star Bracket)** — Single Elimination (`Bo1` R1/R2/QF with 40-min deadline; Top 4 Play-in Semis/Final `Bo3` Swap + Armageddon).
- **Stage 2: Nhánh Kẻ Đổ Bộ (Challenger Bracket)** — Feeder bracket into Play-offs *(exact per-round preset mapping tracked as an open question)*.
- **Stage 3: Play-off Chạm trán Teyvat (Teyvat Showdown)** — Double Elimination (`Bo3` Swap + Armageddon; Grand Final `GrandFinal_CrownBo5Bo7`).

## Goals / Non-Goals

**Goals:**
- Encode every Star Cup match state transition deterministically in pure, unit-testable C# ruleset classes (`StarCupRuleset`) with zero coupling to DB/Discord/Blazor so they can be implemented and tested immediately.
- Build a standalone `2560x1440` (native `1920x1200` game slot) Fluent UI 5.1.0 Blazor preview prototype (mock state, VI default + EN toggle) in parallel with #105 so layout and broadcast polish can be reviewed early.
- Prevent manual deck-swap mistakes by automatically delivering copyable share codes, localized Vietnamese copy buttons, and `GitcgSkia` images on all Swap games (Bo3 G2, Grand Final G3/G4/G6).
- Deliver Vietnamese Discord bot UX for `GitcgNetCord.Tournament` (explicit exception to `MainApp`'s English-only rule) and Vietnamese-default `VI / EN` broadcast UI.

**Non-Goals:**
- Modifying `MainApp` user-facing behavior, `MatchTracker`, or `InternalApi`. (Shared helper moves live separately in PR #107.)
- Hardcoding a single irreversible Armageddon Discord bidding UX before referees align — ship `AuctionMode = Manual` first while keeping the model neutral (`Manual | Interactive`).
- Reading live in-game HP/dice/round counts or turn order from HoYoLAB (HoYoLAB exposes post-match summaries only; live Armageddon round tracking is Producer-driven, and `FirstBidderPlayerId` is selected manually by referee/players).
- Enforcing duplicate-deck or duplicate-character restrictions in code until verified against the official Battlefy ruleset (tracked as an open question).

## Decisions

### 1. Grand Final Genius Crown State Machine
Model `GrandFinalCrownState` explicitly as an immutable value transition so every edge case is trivially unit-testable:
- Initial state: `UpperWins = 0`, `LowerWins = 0`, `CrownHolder = Upper`, `GameNumber = 1`, `IsMatchOver = false`.
- Before game starts:
  - If `UpperWins == 3 && LowerWins == 3` (`GameNumber == 7`): `Game7WinnerTakesAll = true`, `CheckmateFor = null` (UI renders **`SUDDEN DEATH / WINNER TAKES ALL`** rather than a Checkmate badge).
  - Else if `CrownHolder == Upper && UpperWins >= 2`: `CheckmateFor = Upper`.
  - Else if `CrownHolder == Lower && LowerWins >= 2`: `CheckmateFor = Lower`.
- On game completion (winner `W`):
  - Increment `W`'s win count.
  - If `Game7WinnerTakesAll`: match ends immediately (`Champion = W`).
  - Else if `CheckmateFor == W`: match ends immediately (`Champion = W`).
  - Else if `CrownHolder == Upper && LowerWins == 3`: transfer `CrownHolder = Lower` (Upper loses Crown; next game is Checkmate for Lower).
  - Else if `CrownHolder == Lower && UpperWins == 3`: transfer `CrownHolder = Upper` (pushes match to Game 7 at 3–3, where `Game7WinnerTakesAll = true`).
  - Advance `GameNumber`.

### 2. Fixed Deck Sequence & Reveal Semantics
- **Initial deck reveal (both `Bo3_SwapArmageddon` and `GrandFinal_CrownBo5Bo7`):**
  - While only one player has submitted and confirmed their 2 decks (`D1`, `D2`), submissions remain strictly hidden from the opponent and public broadcast views.
  - Once **both** players confirm both decks, **both players' 2 decks are revealed pre-match** to the opponent, Caster Room, and OBS Overlay.
- **`Bo3_SwapArmageddon`:**
  - `G1`: **Blind pick** — each player secretly selects 1 of their 2 (already-revealed) decks; both picks reveal simultaneously once locked.
  - `G2`: Swap `G1` decks (`A` plays `B.G1`, `B` plays `A.G1`).
  - `G3`: Armageddon (auction winner may submit optional hidden `Deck3`, revealed right before `G3` starts; loser picks 1 of their original 2 decks).
- **`GrandFinal_CrownBo5Bo7`:**
  - `G1`: `D1 vs D1`
  - `G2`: `D2 vs D2`
  - `G3`: Swap `G1` (`A` plays `B.D1`, `B` plays `A.D1`)
  - `G4`: Swap `G2` (`A` plays `B.D2`, `B` plays `A.D2`)
  - `G5`: Free pick (1 of 2 submitted decks per player, blind reveal)
  - `G6`: Swap `G5` (`A` plays `B.G5`, `B` plays `A.G5`)
  - `G7`: Armageddon (same rules as Bo3 G3; **Sudden Death / Winner Takes All**).

### 3. Swap Handoff & Deck Image Rendering
- Consume `GitcgSkia.ImageCreators.Deck.DeckImageCreatorCollection` and `GitcgNetCord.Core`'s `CopySharingCodeComponentInteraction` (moved from `MainApp` in **PR #107**) to post the opponent's 68-character share code text, a Vietnamese copy button (e.g., `"Sao chép mã bộ bài"`), and the rendered PNG preview immediately when a Swap game initializes.
- Always dispose generated image streams (`await using`) right after Discord upload.

### 4. Armageddon Neutral Auction Model (`Manual`-First)
- Store `TournamentArmageddonAuction`:
  - `AuctionMode` (`Manual` | `Interactive`, default `Manual`)
  - `StartingRoundLimit` (default `15`)
  - `FirstBidderPlayerId` (player who went second in the previous game — **entered/selected manually** by referee/players since HoYoLAB does not expose live turn order)
  - `WinnerPlayerId`, `BidRoundLimit`
  - `OptionalDeck3Code` (hidden until reveal right before game start)
  - `CurrentRoundLive` (stored in Redis live state for instant `+1 / -1 / Reset` broadcast updates)
- `Manual` mode lets referees finalize bidding from voice/chat immediately via Discord or Producer Panel. Interactive Discord bidding buttons + timer can be added later without schema changes.

### 5. `Bo1_Timed40` Deadline Evaluator & Worker
- Separate deadline evaluation into a pure C# helper (`Evaluate(nowUtc, deadlineUtc, sentFlags) -> None | Send10m | Send5m | MarkOverdue`) so timer logic is 100% unit-testable without `BackgroundService` or PostgreSQL.
- When integrated with #105, persist `RoundDeadlineUtc` and idempotent `Reminder10mSentAt` / `Reminder5mSentAt` / `OverdueEscalatedAt` columns on `TournamentMatch` in `TournamentDbContext` so container restarts never lose timer state.
- Poll every ~15s, post **Vietnamese** Discord reminders, and flag `Overdue` for referee action (never auto-DQ).

### 6. Broadcast UI Architecture (`2560x1440` Unified Canvas, Fluent UI 5.1.0, Prototype-First)
- Uses `Microsoft.FluentUI.AspNetCore.Components` **5.1.0** (matching `Directory.Packages.props`).
- Unified **`2560x1440` (2K, 16:9)** logical OBS canvas with zero black areas (Winter Moon backdrop fills 100% of canvas and waiting game slot; YouTube Live outputs `2560x1440`, Facebook Live scales OBS output to `1920x1080` Lanczos):
  - **Left Rail (`640x1440`):** Mode A (Live: Player 1 top / Player 2 bottom with circular avatar ring, star win-pips `★`, Crown badge `♛`, center *Hội quán Đuôi Mèo* + Checkmate / Sudden Death / Armageddon HUD); Mode B (vertical `1200x1630`-ratio Deck Sheet inspect for 3 characters + 30 action cards). *(Backlog Mode C: dual 30-card grids stacked top/bottom in the left rail.)*
  - **Top Bar (`1920x96`):** event logo/title, round, and timer pill.
  - **Game Slot (`1920x1200` native `16:10`, zero overlap):** embedded VDO.Ninja (`cleanoutput=1&transparent=1`) or transparent cutout (`?cutout=true`).
  - **Bottom Bar (`1920x144`):** single-row `LIVE` ticker/sponsor strip + compact `G1–G7` sequence chips.
- Separate Razor components under `src/GitcgNetCord.Tournament/Components/StarCup/`:
  - `StarCupProducerPanel.razor` (requires `Producer` token after #105)
  - `StarCupCasterRoom.razor` (requires `Caster` or `Producer` token; read-only controls when `Caster`)
  - `StarCupBroadcastOverlay.razor` (requires `ObsOverlay` token; `?cutout=true` toggles transparent video slot)
- Can be previewed standalone using an in-memory mock state harness before binding to `RedisTournamentStateBus` and scoped tokens from #105.
- Vietnamese (`VI`) is the default UI language with an instant `VI / EN` switcher.

## Independent Development Breakdown

| Workstream | Depends On | Can Start Now? | Target Branch |
|---|---|---|---|
| Shared helpers (`DeckImageCreatorCollection` → `GitcgSkia`, `CopySharingCodeComponentInteraction` → `GitcgNetCord.Core`, VI exception docs) | — | **Yes** (PR #107) | `dev` |
| Pure C# `StarCupRuleset` skeleton + xUnit tests | — | **Yes** | `tournament/star-cup-winter-moon` |
| Broadcast UI `2560x1440` Fluent UI 5.1.0 prototype (`1920x1200` game slot, mock state, VI/EN) | — | **Yes** (Draft PR #109) | `tournament/star-cup-winter-moon` |
| DB migration, `MatchDeadlineWorker`, `SwapDeckHandoffService`, Vietnamese NetCord interactions, Redis/token wiring | PR #107 + PR #105 | After #105 | `tournament/star-cup-winter-moon` |
| Deck image upload scan + preview + confirm gate | PR #104 | After #104 | `tournament/star-cup-winter-moon` |

## Risks / Trade-offs

- **[Risk] Game 7 Armageddon auction UX undecided before coding starts** -> *Mitigation:* Ship `AuctionMode = Manual` first behind a neutral model; add interactive button bidding in a focused follow-up PR once referees align.
- **[Risk] Accidental double-increment on Armageddon round counter during fast live play** -> *Mitigation:* Provide `-1` and `Reset` right next to `+1` on Producer Panel with clear visual warning when `CurrentRound > BidRoundLimit`.
- **[Risk] Container restart during a 40-minute Bo1 round** -> *Mitigation:* Persist `RoundDeadlineUtc` and sent-reminder timestamps in PostgreSQL so reminders remain idempotent and accurate across restarts.
- **[Risk] Viewers confused by Crown badge in Game 7 (3–3)** -> *Mitigation:* Hide the Checkmate badge at 3–3 and display a prominent **`SUDDEN DEATH / WINNER TAKES ALL`** indicator.

## Open Questions

1. **`Bo1_Timed40` start trigger & deck requirement:** Does the 40-minute timer start per match room creation or as a global round timer, and is deck submission required in Bo1 or only result reporting?
2. **Stage 2 (*Nhánh Kẻ Đổ Bộ / Challenger Bracket*):** Which preset (`Bo1_Timed40` / `Bo3_SwapArmageddon`) applies to each Challenger round according to Battlefy?
3. **Interactive Armageddon Discord UX:** Finalize button decrement + resetting 3-count timer vs pass/lock buttons after referee discussion (`Manual` ships first).
4. **Duplicate deck / duplicate character rules:** Confirm against official Battlefy rules whether `D1`/`D2` (and optional `Deck3`) must prohibit duplicate decks or overlapping characters before enforcing in code.
5. **Official Winter Moon branding assets:** Confirm final logo asset, hex color palette, and sponsor/credit lower-third text to replace placeholder CSS variables.
