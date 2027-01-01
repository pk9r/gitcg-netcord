# Design

## Context

Builds directly on Phase 1 (`feat/match-recorder-phase-1`, PR #118). `GitcgEngine` remains a pure `net11.0` class library with zero external dependencies.

## Goals / Non-Goals

**Goals:**
- Implement complete GITCG combat math, elemental aura/reaction rules, board caps, counter semantics, `TriggerBus`, `RollPhase`/`ActionPhase`/`EndPhase` FSM, `PendingChoice`, and `PreparedSkillState` helpers.
- Expose a minimal `IMatchRuleProvider` seam so Phase 3 card packs plug in skill/card handlers and element lookups without rewriting `MatchEngine`.
- Preserve full determinism, `UndoLastCommand()`, and `RebuildFromCommands(...)` across every Phase 2 command.

**Non-Goals:**
- Specific 12-character / 50-action-card definitions and JSON metadata packs (Phase 3).
- Compact Notation formatter, EN/VI event localization, or `IExternalReplayAdapter` (Phase 4).
- Persistence, operator auth, or Blazor UI (Phases 5–6).

## Decisions

### 1. Ordered `CombatPipeline` with Built-in Core Reaction Statuses
- Separate combat math into `src/GitcgEngine/Engine/CombatPipeline.cs` so both `MatchEngine` commands and `EndPhase` summons (e.g., `burning_flame`) invoke one canonical path.
- Built-in status/summon behaviors handled directly in Phase 2:
  - `frozen`: blocks `UseSkillCommand`; shattered (`+2` DMG) and consumed on `Physical` or `Pyro` hit; removed at End Phase.
  - `crystallize_shield`: team status with `CounterKind.Stack` (max 2), absorbs 1 non-piercing DMG per stack.
  - `dendro_core`: team status with `CounterKind.Stack` (max 1), consumed for `+2` DMG on next `Pyro` or `Electro` hit to active character.
  - `catalyzing_field`: team status with `CounterKind.Usage` (2), consumed for `+1` DMG on next `Dendro` or `Electro` hit to active character.
  - `burning_flame`: summon (`ElementType.Pyro`, `Usage = 1`, max 2), deals 1 Pyro DMG to opposing active character at End Phase.
- Swirl applies 1 elemental DMG of the swirled element to standby characters (recursing safely with `depth` guard so standby reactions fire accurately).

### 2. Priority-Ordered `TriggerBus`
- `TriggerBus` stores `TriggerRegistration(TriggerHook Hook, int Priority, string Key, Action<TriggerContext> Handler)` ordered by `(Priority, registrationOrder)`.
- Exposes hooks required by Phase 3 cards without forcing reflection or dynamic dispatch.

### 3. `IMatchRuleProvider` Seam (Clean Decoupling from Phase 3)
- `MatchEngine` accepts an optional `IMatchRuleProvider? ruleProvider = null` constructor argument.
- `IMatchRuleProvider` provides optional metadata/handlers for:
  - Character element lookup (used by `TuneCardCommand`; defaults to converting the die to `DiceType.Omni` when no provider is present).
  - Skill descriptor + execution delegate (when absent, default Phase 2 skill resolution validates provided dice, checks `frozen`/defeat, increments energy or consumes burst energy, and deals optional damage via `CombatPipeline`).
  - Action card descriptor (`ActionCardType`, `DiceCost`, `IsFastAction`) + execution delegate (enforces `Fullness` on `Food` and 1/game on `ArcaneLegend`).
- Phase 2 tests can inject lightweight stub providers to exercise every hook, food cap, arcane legend cap, fast switch, and `PendingChoice` flow cleanly.

### 4. Minimal Additions to `GameState` / `PlayerState`
- Add `bool HasRolledThisRound = false` to `PlayerState` (default `false` keeps Phase 1 JSON compatible).
- Add `PlayerId? PendingDefeatSwitchPlayer = null` to `GameState` (default `null` keeps Phase 1 JSON compatible).
- Update `MatchEngineFoundationTests.DeferredPhase2Command_ReturnsStructuredErrorWithoutMutation` to verify `NOT_IMPLEMENTED_PHASE` is replaced by real Phase 2 validation (e.g., `SubmitDiceRollCommand` now executes in `RollPhase` and rejects wrong die counts cleanly!).

## Risks / Trade-offs

- **Reaction recursion on Swirl** → Bounded recursion depth guard and deterministic slot ordering (`0, 1, 2`) prevent infinite loops while preserving standby reaction triggers.
- **Exact balance quirks of newly added 6.x cards** → Handled inside Phase 3 card handlers rather than special-casing Phase 2 core mechanics.
- **Stacked PR base (`feat/match-recorder-phase-1`)** → Retarget to `feat/match-recorder` once PR #118 merges; no changes made to `ci.yml` for the temporary phase branch.
