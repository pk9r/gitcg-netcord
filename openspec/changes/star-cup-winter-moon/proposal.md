## Why

The upcoming **Star Cup Open: Winter Moon** (*Hội Quán Đuôi Mèo*, Battlefy `68d7ea8e309f2d00478fc9f8`) features bespoke competitive rulesets (40-minute Bo1 rounds, Bo3 Deck-Swap + Armageddon reverse auction, and a Hybrid Bo5/Bo7 Grand Final with the **Genius Crown**, **Checkmate Game**, and **Sudden Death Game 7**) plus a custom `2560x1440` broadcast overlay (zero-overlap `1920x1200` native `16:10` game slot + `640x1440` left rail) tailored for YouTube/Facebook livestreaming and commentator rooms. Keeping these event-specific rules and visuals on the dedicated release branch **`tournament/star-cup-winter-moon`** keeps `dev`/`main` reusable across future tournaments while preserving an exact frozen snapshot of this event.

Tracking issue: #103.
Dependencies:
- **PR #107** (`shared-tournament-helpers` on `dev`): moves `DeckImageCreatorCollection` into `GitcgSkia` and `CopySharingCodeComponentInteraction` into `GitcgNetCord.Core` (with optional localized button label), and documents the Vietnamese-language exception for `GitcgNetCord.Tournament`.
- **PR #105 / #101** (`tournament-platform-foundation` on `dev`/`main`): standalone service host, `TournamentDbContext`, Redis state bus, VDO.Ninja provider, and scoped token auth.
- **PR #104 / #102** (`deck-image-scanner` on `dev`/`main`): `IDeckImageScannerService` for exported deck image submission.

## What Changes

- Implement the 3 **Star Cup Open: Winter Moon** format presets plugging into `ITournamentFormatRuleset` (pure C# ruleset state machines can be built and unit-tested independently before #105/#104 land):
  1. **`Bo1_Timed40`** (*Star Bracket R1, R2, Quarterfinals*): Single-game standard match with a **40-minute** submission timer (reminder pings at 10m and 5m remaining; overdue flag + referee ping on expiry — **no auto-DQ**). *(Open question: start trigger and whether deck submission is required in Bo1.)*
  2. **`Bo3_SwapArmageddon`** (*Play-in & Play-off*): 2-deck submission (68-char sharing code **or** exported deck image via shared Deck Image Scanner, always showing rendered preview + confirmation before lock). Once both players confirm both decks, **both decks are revealed pre-match** to the opponent, Caster Room, and OBS Overlay. Game 1 still uses a **blind pick** (1 of the 2 revealed decks selected privately and revealed simultaneously), followed by automatic Game 2 **Swap** (bot posts opponent's share code + Vietnamese copy button + `GitcgSkia` image), and Game 3 **Armageddon** reverse auction starting from 15 rounds (`AuctionMode = Manual` ships first; neutral schema supports `Interactive` later; optional **Deck 3** remains hidden until right before Game 3 starts).
  3. **`GrandFinal_CrownBo5Bo7`** (*Teyvat Showdown Grand Final*): Fixed 7-game deck sequence (G1 D1vD1, G2 D2vD2, G3 Swap G1, G4 Swap G2, G5 Free pick, G6 Swap G5, G7 Armageddon) with the **Genius Crown**, **Checkmate Game**, Crown steal/reclaim logic, and **`SUDDEN DEATH / WINNER TAKES ALL` Game 7** when tied 3–3 (hiding the Checkmate badge so viewers are not confused).
- **Standalone Vietnamese bot & bilingual Web UI:** Because `GitcgNetCord.Tournament` is a dedicated tournament bot, all of its Discord user-facing text uses **Vietnamese** (documented exception to `MainApp`'s English-only rule; see PR #107). The Web UI defaults to **Vietnamese** with a **`VI / EN`** toggle.
- Build the bespoke **Star Cup Open: Winter Moon** live web UI (`2560x1440` unified canvas with `1920x1200` game slot, `Microsoft.FluentUI.AspNetCore.Components` **5.1.0**) — prototypeable standalone with mock state before wiring to #105's Redis/token shell (Draft PR #109):
  - **Producer Panel:** featured-match switching, score/game/active-deck overrides, **live Armageddon round counter** (`+1 / -1 / Reset` + bid limit), branding customization (colors, logo, title), notes/lower-third, `VI / EN` switcher.
  - **Caster Room:** embedded VDO.Ninja game share, deck slots & character icons, expandable card list panel, caster notes (read-only against accidental score mutations).
  - **OBS Broadcast Overlay (`2560x1440`):** `640x1440` left rail (star win-pips, **Genius Crown**, **Checkmate**, **`SUDDEN DEATH / WINNER TAKES ALL`**, live Armageddon counter, or vertical Deck Sheet), `1920x96` top bar (logo/title/round/timer), untouched `1920x1200` VDO.Ninja or transparent cutout slot (`?cutout=true`), `1920x144` bottom ticker + `G1–G7` strip, `VI / EN` toggle.
- **No additional external services beyond the foundation PR (#105):** reuses `GitcgNetCord.Tournament`, `gitcg_tournament_db`, Redis (`gitcg:tournament:*`), `GitcgSkia`, `GitcgNetCord.Core`, and `IDeckImageScannerService`. Any extra Armageddon/Crown fields live in a `TournamentDbContext` migration applied strictly via `dotnet ef` CLI.

## Capabilities

### New Capabilities
- `star-cup-ruleset`: Star Cup Open: Winter Moon multi-stage ruleset presets (`Bo1` 40-min timer, `Bo3` Swap + Armageddon, `Grand Final` Bo5/Bo7 Genius Crown + Checkmate + Sudden Death Game 7), deck submission via code or exported image with confirmation, pre-match 2-deck reveal with blind G1 pick & hidden Armageddon Deck 3, automatic Swap-game deck sharing, and Vietnamese tournament bot interactions.
- `star-cup-broadcast-ui`: Bespoke Star Cup Open: Winter Moon Producer Panel, Caster Room, and `2560x1440` OBS Broadcast Overlay (`1920x1200` game slot, `Microsoft.FluentUI.AspNetCore.Components` 5.1.0) with Genius Crown / Checkmate / Sudden Death badges, live Armageddon round counter, vertical Deck Sheet view, reusable event branding configuration, and Vietnamese-default `VI / EN` support.

## Impact

- Branch: **`tournament/star-cup-winter-moon`** (branched from `main`; independent pure C# ruleset and Fluent UI preview prototype can land immediately without waiting for #105 / #104).
- `src/GitcgNetCord.Tournament/Rulesets/StarCup/`: Pure C# ruleset state machines, Swap deck router, Armageddon auction model (`AuctionMode = Manual | Interactive`), `Bo1Timed40` deadline evaluator, and (after #105) hosted `MatchDeadlineWorker` + `SwapDeckHandoffService`.
- `src/GitcgNetCord.Tournament/Components/StarCup/`: Producer Panel, Caster Room, OBS Overlay `2560x1440` components (Fluent UI 5.1.0), CSS theme placeholder variables, mock-state preview harness, and VI/EN localization resources.
- `tests/GitcgNetCord.Tournament.Tests/StarCup/`: Comprehensive xUnit state-machine tests covering every Grand Final Crown/Checkmate/G7 path, Swap deck routing, `Bo1Timed40` reminder/overdue logic, deck reveal privacy, and permission checks.
