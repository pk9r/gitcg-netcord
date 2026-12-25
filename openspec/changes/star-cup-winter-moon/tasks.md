## 1. Domain Model & EF Core Migration

- [ ] 1.1 Add Star Cup domain models (`GrandFinalCrownState`, `TournamentArmageddonAuction`, `StarCupPresetType`, `ArmageddonAuctionMode`, `RoundDeadlineUtc` + idempotent reminder columns) under `src/GitcgNetCord.Tournament/Rulesets/StarCup/`.
- [ ] 1.2 Generate and verify `TournamentDbContext` migration via CLI (never at runtime in `Program.cs`):
  - `dotnet ef migrations add AddStarCupRulesetState --project src/GitcgNetCord.Tournament --startup-project src/GitcgNetCord.Tournament`
  - `dotnet ef database update --project src/GitcgNetCord.Tournament --startup-project src/GitcgNetCord.Tournament`

## 2. Ruleset Engine & Timers (`src/GitcgNetCord.Tournament`)

- [ ] 2.1 Implement `Bo1Timed40Ruleset` and PostgreSQL-backed `MatchDeadlineWorker` (10m and 5m reminder pings, `Overdue` flag + referee escalation, zero auto-DQ).
- [ ] 2.2 Implement `Bo3SwapArmageddonRuleset` (secret 2-deck submission, blind G1 pick reveal, G2 Swap state, G3 Armageddon auction state with `AuctionMode = Manual` + optional Deck 3 reveal + exceeded-limit loss).
- [ ] 2.3 Implement `GrandFinalCrownBo5Bo7Ruleset` (fixed G1–G7 sequence, Crown holder & Checkmate detection, Crown steal at 3 wins, reclaim at 3–3, winner-takes-all G7 Armageddon).
- [ ] 2.4 Implement `SwapDeckHandoffService` reusing `GitcgSkia` (`DeckImageCreatorCollection`) to post copyable share code + button + rendered PNG (with deterministic stream disposal) on every Swap game.
- [ ] 2.5 Integrate `IDeckImageScannerService` (from #102) into deck submission flow so players can submit via 68-char code or exported image with rendered preview, low-confidence warnings, and explicit **Confirm** button before lock.

## 3. NetCord Bot Interactions (English UI)

- [ ] 3.1 Add guild-only, role-checked Discord interactions for deck submission (code / image + confirm), blind pick buttons, Swap notifications, referee Armageddon manual entry (`winner`, `bidRoundLimit`, optional `deck3`), Crown status display, and overdue referee resolution controls.
- [ ] 3.2 Add explicit authorization checks rejecting non-participant deck/pick/score clicks and player-initiated referee overrides ephemerally in English.

## 4. Bespoke Live Broadcast Web UI (`1920x1080`, VI/EN)

- [ ] 4.1 Implement `StarCupBroadcastOverlay.razor` (`1920x1080` canvas, embedded VDO.Ninja & `?cutout=true` transparent mode, scorebar, deck slots with 3 character icons & status, optional card list popup, **Genius Crown** & **Checkmate** badges, live Armageddon round counter & bid limit, timer/lower-third, theme CSS variables from `TournamentBranding`).
- [ ] 4.2 Implement `StarCupCasterRoom.razor` (VDO.Ninja game view, expandable active-deck card list, caster notes, zero mutating controls for `Caster` token).
- [ ] 4.3 Implement `StarCupProducerPanel.razor` (featured-match switcher, score/deck/Crown overrides, Armageddon `+1 / -1 / Reset` round controls, OBS card-list toggle, VI/EN switcher, lower-third editor, branding color/logo/title editor).
- [ ] 4.4 Add VI/EN localization resources and default Winter Moon branding seed option.

## 5. Verification & Unit Tests

- [ ] 5.1 Write comprehensive xUnit tests in `tests/GitcgNetCord.Tournament.Tests/StarCup/` covering:
  - Every `GrandFinalCrownState` path (3–0, 3–1, 3–2 Upper win; Lower steal at 3–0/3–1/3–2; Lower Checkmate win at 4–x; Upper reclaim at 3–3; Game 7 winner-takes-all & bid-limit loss).
  - Fixed G1–G7 deck routing & Swap handoff assertions.
  - `Bo1Timed40` 10m/5m reminders idempotency and overdue escalation without auto-DQ.
  - Deck submission privacy (hidden until both confirm), image scan confirmation gate, and non-participant/non-referee permission rejection.
- [ ] 5.2 Run scoped xUnit test suite and verify build:
  - `dotnet build src/GitcgNetCord.Tournament/GitcgNetCord.Tournament.csproj`
  - `dotnet test tests/GitcgNetCord.Tournament.Tests/GitcgNetCord.Tournament.Tests.csproj`
