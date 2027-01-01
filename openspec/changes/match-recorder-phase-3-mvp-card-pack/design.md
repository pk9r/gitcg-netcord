# Design

## Context

Builds on Phase 1 (`feat/match-recorder-phase-1`, PR #118) and Phase 2 (`feat/match-recorder-phase-2`, PR #119). Exact `ItemId`, `Name`, `Element`, `MaxHp`, `MaxEnergy`, `CardType`, `Cost`, and `Tags` for all 12 characters and 50 action cards were fetched directly from HoYoLAB's public `event/cardsquare/decode_card_code` API on Jan 1, 2027.

## Goals / Non-Goals

**Goals:**
- Deliver the hybrid card architecture (embedded versioned JSON metadata + C# Fluent rule handlers) keyed by `(GameVersion, CardId)`.
- Register all 12 characters and 50 action cards from Issue #110's 4 meta decks.
- Make `CardDefinitionRegistry` directly plug into `MatchEngine` via `IMatchRuleProvider`.
- Provide transparent `IsEffectVerified` markers separating exact classic/verified mechanics from baseline handlers on newer-patch cards (e.g., 6.x/7.x additions like Linnea, Illuga, Columbina, Varka, Mavuika, Elemental Transfiguration, Moonsign, Zeitlind).

**Non-Goals:**
- Full 100+ character roster beyond the 4 MVP decks.
- Compact Notation formatter, EN/VI event localizer, or `IExternalReplayAdapter` (Phase 4).
- Persistence, operator auth, or Blazor UI (Phases 5–6).

## Decisions

### 1. Versioned Embedded JSON Resources (`Cards/Data/<gameVersion>/`)
- Store `roles.json` and `actions.json` under `src/GitcgEngine/Cards/Data/current/` as `<EmbeddedResource>`.
- Each JSON file carries `"gameVersion": "current"` and typed entries matching HoYoLAB `ItemId`s so future historical patches simply add `Cards/Data/<patch>/` without modifying engine code.
- `CardMetadataLoader` deserializes via `EngineJsonDefaults.Options`.

### 2. Clean Separation Between Metadata and Handlers
- `RoleCardDefinition` / `ActionCardDefinition` hold immutable data (ID, canonical key, English reference name, element, HP, energy, cost, tags, `IsEffectVerified`, skill list).
- `MvpCurrentPack` binds strongly-typed C# handlers (using `RuleContextExtensions`) and `TriggerBus` hooks (for artifacts, supports, food, fast-switch/cost-reduction buffs, and passive/summon triggers) into `CardDefinitionRegistry`.
- Unknown card IDs or unverified cards remain inspectable via `CardDefinitionRegistry.GetUnverifiedCardIds()`.

### 3. Honesty Over Fabrication (`IsEffectVerified`)
- Classic/verified staples (e.g., *Chongyun*, *Razor*, *Yae Miko*, *Lyney*, *Azhdaha*, *Sethos*, *Goldflame Qucusaur Tyrant*, *Strategize*, *The Bestest Travel Companion!*, *Changing Shifts*, *Leave It to Me!*, *Lotus Flower Crisp*, *Northern Smoked Chicken*, *Elemental Resonance: Woven Flames*, *Gambler's Earrings*, *Stormterror's Lair*, *Chinju Forest*, *Chang the Ninth*, *Treasure-Seeking Seelie*, *Countdown to the Show: 3*, *Fish and Chips*, *The Legend of Vennessa*, *The Boar Princess*, *Lyresong*, *Lunar Cycles Unending*, etc.) get accurate mechanics.
- Newer-patch cards whose exact in-game wording/numbers should be double-checked when recording live matches (*Linnea*, *Illuga*, *Columbina*, *Varka*, *Mavuika*, *Elemental Transfiguration*, *Moonsign: Ascendant Gleam*, *Zeitlind*, *Cleaning Time*, *Genius's Upgrade Technique*, *To the Moon*, *Witch's Homework*, etc.) receive working, cost-accurate baseline handlers flagged `isEffectVerified: false`.

## Risks / Trade-offs

- **Newer-patch card balance drift** → `isEffectVerified` makes every unverified card discoverable in tests and JSON without hiding assumptions.
- **No `IMatchRng` inside `RuleExecutionContext`** → In Phase 3, `DrawCards` consumes the player's top deck slot (already ordered/shuffled in `Simulated`, or `Unknown` in `External`!) and `GenerateDice` appends concrete dice directly; if a Phase 4+ card needs runtime RNG draws beyond deck order, `IMatchRng` can be threaded into `RuleExecutionContext` cleanly.
