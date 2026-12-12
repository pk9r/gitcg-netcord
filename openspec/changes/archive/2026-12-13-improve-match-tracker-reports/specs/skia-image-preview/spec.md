## MODIFIED Requirements

### Requirement: Standalone offline preview generation
The preview tool SHALL render all existing Skia image creators (`Simplest`, `GameBackground`, `Genshincards`, `Dashboard`, and `Charts`) plus match-tracker creators (`MatchCard` and `MatchStatsOverview`) and representative edge-case scenarios to PNG files using deterministic offline fixtures without requiring PostgreSQL, Redis, Aspire AppHost, or Discord credentials.

#### Scenario: Generating full offline preview suite
- **WHEN** a developer runs the preview CLI with default options
- **THEN** the tool writes PNG files for every deck, card-stats, and match-tracker layout and edge-case scenario into the output directory and completes with exit code 0

#### Scenario: Filtering preview output by creator
- **WHEN** a developer passes a creator filter option (such as `deck-simplest`, `stats-charts`, `match-card`, or `match-stats`)
- **THEN** the tool renders only the matching creator scenarios into the output directory
