# Design

## Context

Builds on Phases 1–3 (`feat/match-recorder-phase-3`, PR #120). Reuses `EngineJsonDefaults.Options`, `MatchCommand`/`MatchEvent` polymorphic types, and `MvpCurrentPack`.

## Goals / Non-Goals

**Goals:**
- Produce one canonical `MatchTranscriptDocument` wire format ready for Phase 5 PostgreSQL persistence and Phase 6 JSON export/import.
- Keep Compact Notation concise, diff-friendly, and locale-independent.
- Keep `MatchEventFormatter` pure (takes `ICardNameResolver`) so `MainApp` plugs in `HoyolabCardRoleService` / `HoyolabCardActionService` (`en-us`/`vi-vn`) without adding HTTP or cache dependencies to `GitcgEngine`.
- Establish `IExternalReplayAdapter` + `ExternalReplayAdapterRegistry` cleanly without implementing any unverified AGPL-3.0 `piovium` schema parser yet.

**Non-Goals:**
- Concrete `piovium/genius-invokation` JSON schema mapping (deferred post-MVP once external schema compatibility is prioritized).
- HTTP export endpoint or Blazor UI (Phase 6).

## Decisions

### 1. Embedded `CompactNotation` Derived on Export
- `MatchTranscriptSerializer.FromEngine(...)` automatically computes `CompactNotation` from `(GameState metadata, Commands/Events)`.
- On `Deserialize`, `SchemaVersion` is validated (`== 1`, failing cleanly on unsupported future schema versions).

### 2. Compact Notation Grammar
- Header lines start with `@`: `@ver`, `@mode`, `@first`, `@seed` (optional), `@p1 [r0,r1,r2]`, `@p2 [r0,r1,r2]`.
- Body lines use round prefix `R{n}.` and single-character die codes (`O`, `C`, `H`, `P`, `E`, `A`, `G`, `D`, `?`).
- `TryParse` validates header tokens and returns a structured `ParsedCompactNotation` record containing parsed header metadata and raw body lines for round-trip checks and future full command reconstruction.

### 3. Localization Scope
- `MatchEventFormatter` supports `"en-us"` and `"vi-vn"` (falling back to `"en-us"` for unknown locale strings) for all Phase 1–2 event subtypes.
