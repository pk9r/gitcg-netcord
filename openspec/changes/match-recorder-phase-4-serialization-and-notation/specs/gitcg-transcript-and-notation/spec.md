## ADDED Requirements

### Requirement: Self-Contained JSON Transcript Serialization
The engine MUST serialize and deserialize a `MatchTranscriptDocument` carrying `SchemaVersion`, `GameVersion`, `RngMode`, optional `Seed`, `Metadata`, ordered `Commands`, ordered `Events`, and derived `CompactNotation`.

#### Scenario: Full transcript round-trips identically
- **WHEN** a completed multi-round match from `MatchEngine` is exported via `MatchTranscriptSerializer.FromEngine(...)`, serialized to JSON, and deserialized back
- **THEN** `SchemaVersion` equals `1`, `GameVersion`, `RngMode`, `Seed`, `Metadata`, `Commands`, and `Events` match identically
- **AND** replaying the deserialized `Commands` with `MatchEngine.RebuildFromCommands` reproduces the exact same final state and event stream

### Requirement: Language-Neutral Compact Notation
The engine MUST format match transcripts into a deterministic, canonical English Compact Notation independent of UI locale, including header metadata, dice rolls, reveals, choices, plays, skills, damage/reactions, end-round, and outcome lines.

#### Scenario: Compact notation stays identical regardless of UI locale
- **WHEN** the same transcript is formatted alongside `en-us` and `vi-vn` readable event logs
- **THEN** `CompactNotationFormatter.Format(...)` produces byte-identical canonical English output in both cases

#### Scenario: Baseline parser validates header and structured lines
- **WHEN** `CompactNotationFormatter.TryParse(...)` reads a valid generated transcript
- **THEN** it extracts `@ver`, `@mode`, `@first`, player role IDs, and the ordered action/event lines with zero parse errors

### Requirement: Bilingual Human-Readable Event Formatting
The engine MUST provide a localized event formatter supporting `en-us` and `vi-vn` descriptions via an injectable card name resolver.

#### Scenario: Formatting switches cleanly between English and Vietnamese
- **WHEN** a `MatchEvent` stream (including `CardDrawnEvent` unknown/known, `CardRevealedEvent`, `DamageCalculatedEvent`, `ElementalReactionTriggeredEvent`, `MatchEndedEvent`) is formatted for `en-us` and `vi-vn`
- **THEN** English output uses English phrasing and Vietnamese output uses Vietnamese phrasing while referencing resolved card names (or `?` for unknown cards)

### Requirement: External Replay Adapter Seam
The engine MUST expose an adapter contract and registry allowing external replay formats (such as a future `piovium/genius-invokation` adapter) to register without modifying core engine types.

#### Scenario: Registry resolves matching adapter or returns null cleanly
- **WHEN** an `IExternalReplayAdapter` is registered and `FindImportAdapter(payload)` is called
- **THEN** the registry returns the matching adapter when `CanImport` succeeds, or `null` when no adapter matches

### Requirement: Multi-Round Golden Replay Verification
Multi-round golden replays executed with `MvpCurrentPack` MUST remain deterministic across serialization, deserialization, and full command rebuilds.

#### Scenario: Multi-round match with reactions, staples, reveal, and choice reproduces exact snapshot
- **WHEN** the golden replay fixtures are executed against `MatchEngine` + `MvpCurrentPack`
- **THEN** final HP, active characters, event count, and Compact Notation match the expected canonical snapshots
