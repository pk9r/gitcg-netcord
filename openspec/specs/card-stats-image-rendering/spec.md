# card-stats-image-rendering Specification

## Purpose

Provides visual rendering capabilities for Genius Invokation TCG player card statistics into PNG image streams, supporting both Dashboard and analytical Charts layouts with card imagery and data visualizations.

## Requirements

### Requirement: Dashboard card statistics image rendering
The system SHALL render player card statistics into a PNG image stream using a Dashboard layout with a summary header, overall win-rate donut gauge, four ranked horizontal bar-chart panels, circular character head avatars matching the application emoji style, rectangular portrait action card art, and an English threshold footer.

#### Scenario: Rendering Dashboard layout with valid periodic statistics
- **WHEN** valid periodic card statistics with non-zero total games and ranked character and action entries are provided to the Dashboard renderer
- **THEN** the system produces a non-empty PNG image stream displaying player nickname, UID, time period, total games/wins with an overall win-rate donut gauge, ranked horizontal bars with character head avatars and rectangular portrait action card thumbnails, an overall win-rate reference line on win-rate panels, and a footer stating the minimum use-count threshold in English

#### Scenario: Preserving rectangular portrait aspect ratio for action card art
- **WHEN** action card entries with rectangular card artwork are rendered in the Top Used Actions panel
- **THEN** the renderer draws each action card thumbnail in a portrait rectangular frame preserving the card's vertical aspect ratio without squishing or stretching it into a square

#### Scenario: Rendering Dashboard layout when win-rate lists are empty
- **WHEN** total games are greater than zero but no characters meet the minimum use-count filter for win-rate rankings
- **THEN** the system still renders a valid PNG image stream and displays an English empty-filter notice inside the Best Win Rate and Lowest Win Rate panels without failing

### Requirement: Charts card statistics image rendering
The system SHALL render player card statistics into a PNG image stream using an analytical Charts layout containing a KPI header, a Meta Matrix scatter quadrant plot of usage count versus win rate for used characters, and a time-series trend chart derived from recorded snapshots within the reporting period.

#### Scenario: Rendering Charts layout with sufficient snapshot history
- **WHEN** periodic statistics with used characters and two or more snapshot points within the selected period are provided to the Charts renderer
- **THEN** the system produces a non-empty PNG image stream containing the KPI summary, a four-quadrant scatter plot placing character icons cleanly at their usage-count and win-rate coordinates with tight overlap separation (and no fragmented tether line segments), labeled quadrant average reference lines, and a multi-point time-series trend chart with an auto-scaled Y-axis fitted to the observed win-rate range and English axis and legend labels

#### Scenario: Rendering Charts layout with fewer than two snapshot points
- **WHEN** periodic statistics have fewer than two snapshot points available for the selected period
- **THEN** the system produces a valid PNG image stream containing the KPI summary and Meta Matrix scatter plot, and renders a clear English fallback notice in the trend chart panel instead of failing

### Requirement: Card icon fault tolerance and deterministic formatting
The system SHALL gracefully handle missing or unreachable card icon URLs during statistics image rendering and SHALL format all win-rate percentages deterministically with two decimal places, `.` decimal separator, and no space before `%` regardless of host culture.

#### Scenario: Missing or failing card icon URL during rendering
- **WHEN** a card entry has an empty icon URL or its remote icon download fails or returns invalid image data
- **THEN** the renderer substitutes a placeholder graphic or omits the icon cleanly and completes PNG generation without throwing an exception

#### Scenario: Culture-invariant percentage formatting on rendered images
- **WHEN** the renderer executes under a host culture that uses commas or whitespace in percent formatting
- **THEN** all win-rate labels drawn on the Dashboard and Charts images format with `.` and no whitespace before `%` (such as `75.00%`)
