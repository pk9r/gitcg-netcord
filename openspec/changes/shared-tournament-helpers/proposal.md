## Why

Upcoming tournament platform work (`tournament-platform-foundation`, #101) and **Star Cup Open: Winter Moon** (`star-cup-winter-moon`, #103) both assume two reusable helpers already live in shared libraries:
- `DeckImageCreatorCollection` (referenced as living in `GitcgSkia`, while actually defined in `src/GitcgNetCord.MainApp/Models/DeckImageCreatorCollection.cs` and commented out at `src/GitcgSkia/Extensions/ServiceCollectionExtensions.cs:21`).
- `CopySharingCodeComponentInteraction` (defined in `src/GitcgNetCord.MainApp/Commands/Interactions/CopySharingCodeComponentInteraction.cs`, whereas `src/GitcgNetCord.Core` already references `NetCord.Hosting.Services`).

Additionally, the standalone Vietnamese tournament bot (`GitcgNetCord.Tournament`) requires an explicit documented language exception in repository instructions (`AGENTS.md` and `openspec/config.yaml`) so `MainApp` remains 100% English while `GitcgNetCord.Tournament` is allowed to use Vietnamese.

This small prerequisite change can land cleanly on `dev` independently of #101, #102, and #103.

## What Changes

- Move `DeckImageCreatorCollection` from `GitcgNetCord.MainApp.Models` to `GitcgSkia` (e.g., `GitcgSkia.ImageCreators.Deck.DeckImageCreatorCollection`), enable its `AddTransient<DeckImageCreatorCollection>()` registration in `GitcgSkia.Extensions.ServiceCollectionExtensions.AddGitcgSkia()`, and update `MainApp` call sites/imports (removing duplicate DI registration from `MainApp/Extensions/Extensions.cs`).
- Move `CopySharingCodeComponentInteraction` (button builder + custom-ID helper + interaction handler) from `GitcgNetCord.MainApp.Commands.Interactions` to `GitcgNetCord.Core`, supporting configurable button label text so `MainApp` preserves `"Copy sharing code"` (English) while `GitcgNetCord.Tournament` can pass a Vietnamese label (e.g., `"Sao chép mã bộ bài"`).
- Document the `GitcgNetCord.Tournament` Vietnamese-language exception in `AGENTS.md` and `openspec/config.yaml` (no behavior change for `MainApp`).
- **No new infrastructure, databases, caches, or NuGet packages.**

## Capabilities

### New Capabilities
- `shared-deck-helpers`: Shared `DeckImageCreatorCollection` registration in `GitcgSkia` and shared `CopySharingCodeComponentInteraction` helpers in `GitcgNetCord.Core` with preserved `MainApp` behavior and optional localized button/response text.

## Impact

- `src/GitcgSkia/ImageCreators/Deck/DeckImageCreatorCollection.cs` (moved from `MainApp`)
- `src/GitcgSkia/Extensions/ServiceCollectionExtensions.cs` (uncomment registration)
- `src/GitcgNetCord.Core/` (shared `CopySharingCodeComponentInteraction` helper)
- `src/GitcgNetCord.MainApp/` (update imports/DI registration only; zero user-facing behavior change):
  - `Extensions/Extensions.cs`
  - `Modules/Feats/CardCodeModule.cs`
  - `Commands/Interactions/DashboardComponentInteraction.cs`
  - `Commands/Interactions/SelectDecksComponentInteraction.cs`
  - `Commands/Slash/DeckSlashCommand.cs`
  - `GatewayHandlers/CardCodeGatewayHandler.cs`
  - `Plugins/DeckEditorPlugin.cs`
- `AGENTS.md` & `openspec/config.yaml` (already updated by this spec PR to document the `GitcgNetCord.Tournament` Vietnamese-language exception)
- `tests/GitcgNetCord.MainApp.Tests/` & `tests/GitcgSkia.Tests/` (verify DI resolution, custom ID format, and zero regressions)
