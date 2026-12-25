## Why

The upcoming **Star Cup Open: Winter Moon** (*Hội Quán Đuôi Mèo*, Battlefy `68d7ea8e309f2d00478fc9f8`) features bespoke competitive rulesets (40-minute Bo1 rounds, Bo3 Deck-Swap + Armageddon reverse auction, and a Hybrid Bo5/Bo7 Grand Final with the **Genius Crown** and **Checkmate Game**) plus a custom broadcast overlay tailored for Facebook livestreaming and commentator rooms. Keeping these event-specific rules and visuals on the dedicated release branch **`tournament/star-cup-winter-moon`** keeps `dev`/`main` reusable across future tournaments while preserving an exact frozen snapshot of this event.

Tracking issue: #103.
Depends on shared foundations merged/available from `dev`/`main`: #102 (`deck-image-scanner`) and #101 (`tournament-platform-foundation`).

## What Changes

- Implement the 3 **Star Cup Open: Winter Moon** format presets plugging into `ITournamentFormatRuleset`:
  1. **`Bo1_Timed40`** (*Star Bracket R1, R2, Quarterfinals*): Single-game standard match with a **40-minute** submission timer (reminder pings at 10m and 5m remaining; overdue flag + referee ping on expiry — **no auto-DQ**).
  2. **`Bo3_SwapArmageddon`** (*Play-in & Play-off*): Secret 2-deck submission (68-char sharing code **or** exported deck image via shared Deck Image Scanner, always showing rendered preview + confirmation before lock), blind Game 1 pick revealed simultaneously, automatic Game 2 **Swap** (bot posts opponent's share code + copy button + `GitcgSkia` image), and Game 3 **Armageddon** reverse auction starting from 15 rounds (neutral `Manual | Interactive` auction mode pending referee discussion).
  3. **`GrandFinal_CrownBo5Bo7`** (*Teyvat Showdown Grand Final*): Fixed 7-game deck sequence (G1 D1vD1, G2 D2vD2, G3 Swap G1, G4 Swap G2, G5 Free pick, G6 Swap G5, G7 Armageddon) with the **Genius Crown**, **Checkmate Game**, Crown steal/reclaim logic, and **winner-takes-all Game 7** when tied 3–3.
- Build the bespoke **Star Cup Open: Winter Moon** live web UI (`1920x1080`) on top of the foundation's Blazor Interactive Server shell and VDO.Ninja provider:
  - **Producer Panel:** featured-match switching, score/game/active-deck overrides, **live Armageddon round counter** (`+1 / -1 / Reset` + bid limit), branding customization (colors, logo, title), notes/lower-third.
  - **Caster Room:** embedded VDO.Ninja game share, deck slots & character icons, expandable card list panel, caster notes (read-only against accidental score mutations).
  - **OBS Broadcast Overlay (`1920x1080`):** embedded video or transparent cutout mode, top/bottom scorebar, deck slots with status (`Banned` / `Won` / `Active` / `Remaining`), **Genius Crown** & **"Checkmate"** badges, optional card list popup, timer/lower-third, VI/EN toggle.
- **No additional external services beyond the foundation PR (#101):** reuses `GitcgNetCord.Tournament`, `gitcg_tournament_db`, Redis (`gitcg:tournament:*`), `GitcgSkia`, and `IDeckImageScannerService`. Any extra Armageddon/Crown fields live in a `TournamentDbContext` migration applied strictly via `dotnet ef` CLI.

## Capabilities

### New Capabilities
- `star-cup-ruleset`: Star Cup Open: Winter Moon multi-stage ruleset presets (`Bo1` 40-min timer, `Bo3` Swap + Armageddon, `Grand Final` Bo5/Bo7 Genius Crown + Checkmate with winner-takes-all Game 7), deck submission via code or exported image with confirmation, and automatic Swap-game deck sharing.
- `star-cup-broadcast-ui`: Bespoke Star Cup Open: Winter Moon Producer Panel, Caster Room, and `1920x1080` OBS Broadcast Overlay with Genius Crown/Checkmate badges, live Armageddon round counter, card list panel, and reusable event branding configuration.

## Impact

- Branch: **`tournament/star-cup-winter-moon`** (branched from `main`; consumes #101 and #102 once available).
- `src/GitcgNetCord.Tournament/Rulesets/StarCup/`: Ruleset implementations, state machines, Swap handoff service, Armageddon auction domain model (`AuctionMode = Manual | Interactive`), and 40-minute timer worker.
- `src/GitcgNetCord.Tournament/Components/StarCup/`: Producer Panel, Caster Room, OBS Overlay `1920x1080` components, CSS theme, and VI/EN localization resources.
- `tests/GitcgNetCord.Tournament.Tests/StarCup/`: Comprehensive state-machine tests covering every Grand Final Crown/Checkmate/G7 path, Swap deck routing, 40-min timer warnings, and Armageddon bid-limit outcomes.
