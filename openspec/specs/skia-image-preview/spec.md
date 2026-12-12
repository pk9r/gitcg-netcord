# skia-image-preview Specification

## Purpose

Provides a standalone local visual preview workflow and automated golden-image visual regression verification for all Genius Invokation TCG Skia image creators without running the Discord bot or external infrastructure.

## Requirements

### Requirement: Standalone offline preview generation
The preview tool SHALL render all existing Skia image creators (`Simplest`, `GameBackground`, `Genshincards`, `Dashboard`, and `Charts`) plus match-tracker creators (`MatchCard` and `MatchStatsOverview`) and representative edge-case scenarios to PNG files using deterministic offline fixtures without requiring PostgreSQL, Redis, Aspire AppHost, or Discord credentials.

#### Scenario: Generating full offline preview suite
- **WHEN** a developer runs the preview CLI with default options
- **THEN** the tool writes PNG files for every deck, card-stats, and match-tracker layout and edge-case scenario into the output directory and completes with exit code 0

#### Scenario: Filtering preview output by creator
- **WHEN** a developer passes a creator filter option (such as `deck-simplest`, `stats-charts`, `match-card`, or `match-stats`)
- **THEN** the tool renders only the matching creator scenarios into the output directory

### Requirement: Self-contained HTML gallery inspection output
The preview tool SHALL generate a self-contained HTML gallery (`index.html`) in the output directory displaying every rendered PNG alongside its scenario name, dimensions, and layout metadata for local browser inspection.

#### Scenario: Inspecting rendered images via HTML gallery
- **WHEN** preview generation completes for one or more scenarios
- **THEN** the output directory contains an `index.html` file referencing the generated relative PNG paths and optionally opens in the default browser when requested

### Requirement: Optional live deck sharing code preview
The preview tool SHALL support a live deck-code mode that decodes a Genius Invokation TCG sharing code via the public HoYoLAB decode endpoint and caches fetched card icons on local disk without requiring Discord bot authentication or user cookies.

#### Scenario: Previewing a valid deck sharing code in live mode
- **WHEN** a developer runs the preview CLI in live mode with a valid 68-character sharing code
- **THEN** the tool decodes the deck, downloads and caches missing card artwork on local disk, and renders the requested deck image layouts

#### Scenario: Handling invalid sharing code or network failure in live mode
- **WHEN** the provided sharing code fails validation or the remote decode request fails
- **THEN** the tool reports a clear English error message and exits with a non-zero exit code

### Requirement: Rich deterministic synthetic card icons
The shared test and preview fixture layer SHALL generate distinct synthetic card artwork (including element color, border framing, and card label or identifier) instead of uniform solid-color squares while remaining 100% deterministic and offline.

#### Scenario: Rendering offline fixture cards with synthetic artwork
- **WHEN** an image creator requests card artwork during offline preview or automated tests
- **THEN** the fake HTTP handler returns deterministic PNG bytes visually distinguishing character, action, and failing-icon cases without making external network requests

### Requirement: Tolerant golden-image visual regression verification
The Skia test suite SHALL compare rendered PNG output against checked-in golden baseline images for all five image creators and key edge cases using a pixel-diff threshold that tolerates minor cross-platform font rasterization differences between Windows and Linux CI.

#### Scenario: Passing visual regression within cross-platform tolerance
- **WHEN** a rendered PNG matches its golden baseline dimensions and pixel differences remain within configured per-channel and changed-pixel thresholds
- **THEN** the visual regression test passes without modification to baseline files

#### Scenario: Failing visual regression emits diagnostic artifacts
- **WHEN** a rendered PNG differs in dimensions or exceeds configured pixel-diff thresholds compared to its golden baseline
- **THEN** the test fails with diff metrics and writes the actual and highlighted diff PNG files into the test results directory

#### Scenario: Updating golden baselines intentionally
- **WHEN** the test suite is executed with the baseline update environment variable enabled
- **THEN** the suite writes the newly rendered PNGs to the golden baseline directory so intentional layout updates can be reviewed in git
