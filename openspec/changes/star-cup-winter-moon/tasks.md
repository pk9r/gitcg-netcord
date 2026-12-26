## Track A — Independent Now (No Dependency on #104 / #105)

### 1. Pure C# `StarCupRuleset` Skeleton & Tests (`tournament/star-cup-winter-moon`)
- [ ] 1.1 Create minimal pure-C# skeleton under `src/GitcgNetCord.Tournament/Rulesets/StarCup/` (no DB, Discord, or Blazor coupling) containing:
  - `GrandFinalCrownState` (immutable transitions; `Game7WinnerTakesAll = true` and `CheckmateFor = null` at 3–3).
  - Fixed deck-sequence router (`Bo3_SwapArmageddon` G1–G3 and `GrandFinal_CrownBo5Bo7` G1–G7).
  - `TournamentArmageddonAuction` model (`AuctionMode = Manual | Interactive`, default `Manual`, manual `FirstBidderPlayerId`, optional hidden `Deck3`, exceeded-limit loss).
  - `Bo1Timed40` pure deadline evaluator (`None | Send10m | Send5m | MarkOverdue`, zero auto-DQ).
  - Deck submission privacy state (hidden until both confirm; both 2-deck sets revealed pre-match; G1 blind pick & Armageddon Deck 3 remain hidden until reveal).
- [ ] 1.2 Create `tests/GitcgNetCord.Tournament.Tests/StarCup/` with comprehensive xUnit tests covering every `GrandFinalCrownState` path (3–0/3–1/3–2 Upper win, Lower steal at 3–0/3–1/3–2, Lower Checkmate win, Upper reclaim at 3–3, Game 7 Sudden Death & bid-limit loss), fixed G1–G7 deck routing, `Bo1Timed40` reminder/overdue transitions, and reveal privacy rules.
- [ ] 1.3 Run scoped xUnit verification:
  - `dotnet build src/GitcgNetCord.Tournament/GitcgNetCord.Tournament.csproj`
  - `dotnet test tests/GitcgNetCord.Tournament.Tests/GitcgNetCord.Tournament.Tests.csproj`

### 2. Broadcast UI Prototype (`2560x1440` Unified Frame, Fluent UI 5.1.0, VI/EN Mock — Draft PR #109)
- [x] 2.1 Implement standalone Razor components under `src/GitcgNetCord.Tournament/Components/StarCup/` using `Microsoft.FluentUI.AspNetCore.Components` 5.1.0 and placeholder CSS variables:
  - `StarCupBroadcastOverlay.razor` (`2560x1440` unified canvas, `640x1440` left rail with stars / **Genius Crown** / **Checkmate** / **`SUDDEN DEATH / WINNER TAKES ALL`** / Armageddon HUD / vertical Deck Sheet, `1920x96` top bar, `1920x1200` native `16:10` VDO.Ninja / `?cutout=true` slot, `1920x144` bottom ticker + `G1–G7` pills).
  - `StarCupCasterRoom.razor` (VDO.Ninja game view, expandable active-deck card list, caster notes, read-only layout).
  - `StarCupProducerPanel.razor` (featured-match switcher, score/deck/Crown overrides, Armageddon `+1 / -1 / Reset`, Deck Sheet toggle, `VI / EN` switcher, lower-third & branding editors).
- [x] 2.2 Add VI/EN localization resources (default **`VI`**) and a lightweight mock-state Blazor preview harness so layouts can be reviewed before Redis/token auth lands.

## Track B — Integration After #107 & #105 (`tournament-platform-foundation`)

### 3. Domain Persistence & EF Core Migration
- [ ] 3.1 Map Star Cup state models (`GrandFinalCrownState`, `TournamentArmageddonAuction`, `RoundDeadlineUtc` + idempotent reminder columns) into `TournamentDbContext`.
- [ ] 3.2 Generate and verify `TournamentDbContext` migration via CLI (never at runtime in `Program.cs`):
  - `dotnet ef migrations add AddStarCupRulesetState --project src/GitcgNetCord.Tournament --startup-project src/GitcgNetCord.Tournament`
  - `dotnet ef database update --project src/GitcgNetCord.Tournament --startup-project src/GitcgNetCord.Tournament`

### 4. Services & Hosted Worker
- [ ] 4.1 Wrap `Bo1Timed40Ruleset` with PostgreSQL-backed `MatchDeadlineWorker` (idempotent 10m/5m Vietnamese reminders, `Overdue` flag + referee escalation, zero auto-DQ).
- [ ] 4.2 Implement `SwapDeckHandoffService` reusing `GitcgSkia.ImageCreators.Deck.DeckImageCreatorCollection` and `GitcgNetCord.Core`'s `CopySharingCodeComponentInteraction` (from **PR #107**) with Vietnamese copy button label and deterministic stream disposal (`await using`).
- [ ] 4.3 Bind `StarCupProducerPanel`, `StarCupCasterRoom`, and `StarCupBroadcastOverlay` to `RedisTournamentStateBus`, `TournamentBranding`, and scoped `Producer` / `Caster` / `ObsOverlay` tokens.

### 5. NetCord Bot Interactions (Vietnamese UI)
- [ ] 5.1 Add guild-only, role-checked Vietnamese Discord interactions for deck submission (68-char code), pre-match 2-deck reveal, G1 blind pick buttons, Swap notifications, manual referee Armageddon entry (`firstBidder`, `winner`, `bidRoundLimit`, optional `deck3`), Crown status display, and overdue referee resolution controls.
- [ ] 5.2 Add explicit authorization checks rejecting non-participant deck/pick/score clicks and player-initiated referee overrides ephemerally in Vietnamese.

## Track C — Integration After #104 (`deck-image-scanner`)

### 6. Exported Deck Image Submission
- [ ] 6.1 Integrate `IDeckImageScannerService` (from #102) into deck submission flow so players can submit via exported image with `GitcgSkia` rendered preview, low-confidence warnings, and explicit Vietnamese **Xác nhận (Confirm)** button before lock.
- [ ] 6.2 Add xUnit tests covering image scan confirmation gate and rejection of unconfirmed/invalid decks.
