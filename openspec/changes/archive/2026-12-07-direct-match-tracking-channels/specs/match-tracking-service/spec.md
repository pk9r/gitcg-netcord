# Spec Delta

## MODIFIED Requirements

### Requirement: Independent periodic polling and direct REST delivery
The tracking service SHALL execute periodic match polling and deliver Discord match notifications directly via Discord REST without maintaining a Discord Gateway connection or requiring the interactive bot process to be online.

#### Scenario: Interactive bot is offline during a polling cycle
- **GIVEN** the interactive Discord bot service is stopped or restarting for an update while the tracking service, database, and cache remain running
- **WHEN** a tracking-enabled HoYoLAB account completes a new match and the polling interval elapses
- **THEN** the tracking service SHALL detect the new match, persist it to the shared database, and deliver the English match notification embed directly via Discord REST without failing or deferring until the bot reconnects

#### Scenario: Application emoji lookup fails during delivery
- **GIVEN** the tracking service cannot retrieve Discord application emojis during a polling cycle
- **WHEN** a new match notification is built and delivered
- **THEN** the tracking service SHALL fall back to placeholder icons and still deliver the match notification to active destinations

#### Scenario: Destination returns Forbidden or NotFound during direct REST delivery
- **GIVEN** a tracking-enabled account has an active DM, approved guild thread, or approved direct guild channel destination that becomes inaccessible (HTTP 403 Forbidden or HTTP 404 NotFound)
- **WHEN** the tracking service attempts direct REST delivery to that destination
- **THEN** the tracking service SHALL disable that destination in the shared database while continuing delivery to any remaining active destinations
