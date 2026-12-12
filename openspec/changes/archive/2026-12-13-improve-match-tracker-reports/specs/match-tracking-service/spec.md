## MODIFIED Requirements

### Requirement: Independent periodic polling and direct REST delivery
The tracking service SHALL execute periodic match polling and deliver English Discord match notifications (with rendered Skia match-card images and fallback structured text embeds) directly via Discord REST without maintaining a Discord Gateway connection or requiring the interactive bot process to be online.

#### Scenario: Interactive bot is offline during a polling cycle
- **GIVEN** the interactive Discord bot service is stopped or restarting for an update while the tracking service, database, and cache remain running
- **WHEN** a tracking-enabled HoYoLAB account completes a new match and the polling interval elapses
- **THEN** the tracking service SHALL detect the new match, persist it to the shared database, and deliver the English match notification (including Skia match-card image when rendering succeeds, plus Current Streak and Today's W-L context) directly via Discord REST without failing or deferring until the bot reconnects

#### Scenario: Application emoji lookup fails during delivery
- **GIVEN** the tracking service cannot retrieve Discord application emojis during a polling cycle
- **WHEN** a new match notification is built and delivered
- **THEN** the tracking service SHALL fall back to placeholder icons when text fallback is needed and still deliver the match notification to active destinations

#### Scenario: Skia match-card rendering fails during delivery
- **GIVEN** match-card Skia rendering throws or is unavailable during a polling cycle
- **WHEN** a new match notification is built and delivered
- **THEN** the tracking service SHALL fall back to a structured English text embed and still deliver the match notification to active destinations

#### Scenario: Destination returns Forbidden or NotFound during direct REST delivery
- **GIVEN** a tracking-enabled account has an active DM, approved guild thread, or approved direct guild channel destination that becomes inaccessible (HTTP 403 Forbidden or HTTP 404 NotFound)
- **WHEN** the tracking service attempts direct REST delivery to that destination
- **THEN** the tracking service SHALL disable that destination in the shared database while continuing delivery to any remaining active destinations

### Requirement: Independent container packaging and release cadence
The tracking service SHALL be packaged in its own container image (including its Skia rendering dependencies) with a native HTTP `/health` probe and released independently from the interactive bot image so bot feature releases do not rebuild or restart the tracking container.

#### Scenario: Interactive bot release tag is pushed
- **GIVEN** a new bot release tag matching `release-v*` is pushed
- **WHEN** the release automation executes
- **THEN** only the interactive bot container image SHALL be built and published, leaving the tracking service image untouched

#### Scenario: Tracking service release tag is pushed
- **GIVEN** a tracking service release tag matching `tracker-v*` is pushed
- **WHEN** the release automation executes
- **THEN** the tracking service container image SHALL be built from its own Dockerfile (including `GitcgSkia` and `GitcgSharp.Shared` dependencies) with an HTTP `/health` `HEALTHCHECK` and published independently
