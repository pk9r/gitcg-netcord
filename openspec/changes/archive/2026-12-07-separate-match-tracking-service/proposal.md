# Proposal

## Why

`MatchTrackingWorker` currently runs inside `GitcgNetCord.MainApp` alongside Discord Gateway command handling, SkiaSharp image rendering, Semantic Kernel/OpenAI features, and daily/version snapshot jobs. As a result, every bot feature update or restart interrupts the 5-minute match-polling loop and forces rebuilding and redeploying the match-tracking component unnecessarily.

## What Changes

- Extract shared persistence, HoYoLAB integration, OpenBao secret loading, and match-tracking domain/delivery services out of `GitcgNetCord.MainApp` into a shared class library (`src/GitcgNetCord.Core`), while keeping EF Core CLI migrations owned by a single project (`GitcgNetCord.MainApp`).
- Create a standalone minimal ASP.NET Core worker service (`src/GitcgNetCord.MatchTracker`) that hosts `MatchTrackingWorker` and delivers Discord notifications directly via `NetCord.Rest.RestClient` (`AddDiscordRest`) without opening a Discord Gateway WebSocket connection.
- Remove `MatchTrackingWorker` registration from `GitcgNetCord.MainApp` while keeping all `/tcg-track` slash commands, autocomplete providers, `ttrk-toggle` button interactions, `DailySnapshotWorker`, `VersionSnapshotWorker`, and Web/API endpoints in `MainApp`.
- Register the new `match-tracker` .NET project resource in Aspire `AppHost` wired to the existing PostgreSQL (`gitcgnetcorddb`) and Redis (`redis`) resources with `/health` readiness checks via `ServiceDefaults`.
- Add a dedicated `Dockerfile` for `GitcgNetCord.MatchTracker` and a separate GitHub Actions container release workflow triggered by `tracker-v*` tags so bot releases (`release-v*`) no longer rebuild or require restarting the match-tracking container.

## Capabilities

### New Capabilities
- `match-tracking-service`: Standalone match-tracking worker runtime that executes periodic HoYoLAB match polling and direct Discord REST notification delivery independently of the Discord Gateway bot lifecycle, exposes `/health` and `/alive` probes, reuses OpenBao secret bootstrapping, and builds/releases independently via dedicated container tags.

### Modified Capabilities
<!-- None: user-facing match tracking commands, notification embeds, toggle buttons, whitelist filtering, and cleanup rules remain unchanged. -->

## Impact

- **Infrastructure & Aspire AppHost**: No new database or cache instances are introduced; `src/AppHost/AppHost.cs` adds a `match-tracker` `.AddDotnetProject(...)` resource referencing existing `redis` and `gitcgnetcorddb` resources and configured with `.WithHttpHealthCheck("/health")`. Both `MainApp` and `MatchTracker` share PostgreSQL, Redis, and OpenBao (`Discord:Token` / connection strings).
- **Projects & Solution (`GitcgNetCord.slnx`)**:
  - New shared library `src/GitcgNetCord.Core` (entities, `AppDbContext`, shared repositories, HoYoLAB services, `MatchWindowDetector`, `MatchTypeWhitelistFilter`, `MatchTrackingProcessor`, `MatchNotificationDeliveryService`, `ApplicationEmojiCacheService`, `OpenBaoConfigurationExtensions`).
  - New executable service `src/GitcgNetCord.MatchTracker` (`Program.cs`, `MatchTrackingWorker`, `Dockerfile`, `appsettings.json`).
  - `src/SharedUtils` gains the server UTC offset helper (`GetServerUtcOffset`) previously hosted on `DailySnapshotProcessor`.
  - `src/GitcgNetCord.MainApp` and `tests/GitcgNetCord.MainApp.Tests` reference `GitcgNetCord.Core`.
- **CI/CD & Container Releases**:
  - `.github/workflows/ci.yml` continues verifying the full solution (`GitcgNetCord.slnx`).
  - New `.github/workflows/tracker-release.yml` builds and pushes `ghcr.io/<repo>-tracker` on `tracker-v*` tags, leaving `.github/workflows/docker-release.yml` (`release-v*`) scoped to the bot image.
