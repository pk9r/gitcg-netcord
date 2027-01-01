# Proposal

## Why

Phases 1–3 built the pure `GitcgEngine` foundation, combat/reaction/phase loop, and hybrid 4-deck MVP card pack. Before wiring PostgreSQL persistence and the Blazor Quick-Log UI (Phases 5–6), Phase 4 adds the canonical **transcript JSON serializer**, **language-neutral Compact Notation formatter/parser**, **bilingual (`en-us` / `vi-vn`) event description formatter**, **`IExternalReplayAdapter` seam** for future `piovium/genius-invokation` compatibility, and **multi-round Golden Replay tests**.

## What Changes

- Implement **`MatchTranscriptDocument`** and **`MatchTranscriptSerializer`** (`System.Text.Json`, `SchemaVersion = 1`, `GameVersion`, `RngMode`, `Seed`, `Metadata`, `Commands`, `Events`, derived `CompactNotation`).
- Implement **`CompactNotationFormatter`** producing deterministic, language-neutral canonical English notation (headers, `ROLL`, `REROLL`, `DRAW`, `REVEAL`, `PLAY`, `TUNE`, `S0`/`S1`/`S2`, `SW`, `DMG`, `RX`, `CHOICE`, `END`, `WIN`/`DRAW`) plus a baseline `TryParseHeaderAndLines` validator.
- Implement **`ICardNameResolver`** and **`MatchEventFormatter`** rendering readable human descriptions in **`en-us`** and **`vi-vn`** without altering canonical Compact Notation.
- Implement **`IExternalReplayAdapter`** and **`ExternalReplayAdapterRegistry`** as a clean seam for future `piovium/genius-invokation` import/export without coupling core engine models to AGPL-3.0 schemas.
- Add **`CompactNotationTests`** and **`GoldenReplayTests`** (multi-round replay fixtures exercising `MvpCurrentPack` end-to-end, including elemental reactions, staples, partial-info reveals, and `PendingChoice`).

## Capabilities

### New Capabilities
- `gitcg-transcript-and-notation`: Self-contained versioned JSON transcript serialization, language-neutral Compact Notation formatting/parsing baseline, EN/VI human-readable event descriptions, external replay adapter seam, and golden replay determinism verification.

### Modified Capabilities
- None.

## Impact

- **Modified project**: `src/GitcgEngine` (`Serialization/`, `Adapters/`).
- **Modified test project**: `tests/GitcgEngine.Tests` (`CompactNotationTests.cs`, `GoldenReplayTests.cs`).
- **Infrastructure impact**: None.
- **License**: Clean-room C# (MIT); no `piovium/genius-invokation` code or schema copied.
- **Stacked branch note**: Branched from `feat/match-recorder-phase-3` (PR #120).
