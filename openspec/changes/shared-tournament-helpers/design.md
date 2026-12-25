## Context

Fact-finding against `dev` showed:
- `src/GitcgNetCord.MainApp/Models/DeckImageCreatorCollection.cs` is a 16-line wrapper around three `GitcgSkia` creators (`SimplestDeckImageCreator`, `GameBackgroundDeckImageCreator`, `GenshincardsDeckImageCreator`).
- `src/GitcgSkia/Extensions/ServiceCollectionExtensions.cs:21` already has `// .AddTransient<DeckImageCreatorCollection>()` commented out.
- `src/GitcgNetCord.MainApp/Commands/Interactions/CopySharingCodeComponentInteraction.cs` is a 39-line NetCord helper using only `NetCord`, `NetCord.Rest`, and `NetCord.Services.ComponentInteractions`.
- `src/GitcgNetCord.Core/GitcgNetCord.Core.csproj` already references `NetCord.Hosting.Services`, so no new package references are needed.
- Existing `GitcgPainter.ImageCreators.Deck.DeckImageCreatorCollection` is separate and unaffected.

## Goals / Non-Goals

**Goals:**
- Make `DeckImageCreatorCollection` resolvable directly from `AddGitcgSkia()` without referencing `MainApp`.
- Make `CopySharingCodeComponentInteraction` reusable from both `MainApp` and `GitcgNetCord.Tournament` via `GitcgNetCord.Core`.
- Keep `MainApp` user-facing text and custom IDs (`copy-sharing-code:<sharingCode>`) 100% unchanged.
- Document the Vietnamese-language exception for the standalone `GitcgNetCord.Tournament` bot while keeping `MainApp` strictly English.

**Non-Goals:**
- Modifying `GitcgPainter` or removing legacy `GitcgPainter.ImageCreators.Deck.DeckImageCreatorCollection`.
- Changing any Discord command behavior, permissions, or rendering output in `MainApp`.
- Adding Aspire resources, databases, Redis keys, or NuGet packages.

## Decisions

### 1. Move `DeckImageCreatorCollection` to `GitcgSkia`
- Place the class at `src/GitcgSkia/ImageCreators/Deck/DeckImageCreatorCollection.cs` in namespace `GitcgSkia.ImageCreators.Deck`.
- Uncomment `.AddTransient<DeckImageCreatorCollection>()` in `src/GitcgSkia/Extensions/ServiceCollectionExtensions.cs`.
- Remove `src/GitcgNetCord.MainApp/Models/DeckImageCreatorCollection.cs` and remove the duplicate `.AddTransient<DeckImageCreatorCollection>()` line in `src/GitcgNetCord.MainApp/Extensions/Extensions.cs`.
- Update all `MainApp` `using` directives to `GitcgSkia.ImageCreators.Deck`.
- **SkiaSharp lifetime rule:** `DeckImageCreatorCollection` only aggregates transient creator services and holds no native SkiaSharp resources itself; callers continue to deterministically dispose returned image streams (`using` / `await using`).

### 2. Move `CopySharingCodeComponentInteraction` to `GitcgNetCord.Core`
- Place the helper in `src/GitcgNetCord.Core/Discord/Interactions/CopySharingCodeComponentInteraction.cs` (or matching existing `Core` folder convention).
- Preserve existing public API surface used by `MainApp`:
  - `BaseCustomId = "copy-sharing-code"`
  - `GetCustomId(string sharingCode)`
  - `ExecuteAsync(ButtonInteractionContext context, string sharingCode)` (ephemeral reply with the raw sharing code)
  - `CreateCopySharingCodeButton(string sharingCode, string label = "Copy sharing code")` (optional `label` parameter keeps `MainApp` default in English while letting `GitcgNetCord.Tournament` pass Vietnamese text).
- Keep button registration in `src/GitcgNetCord.MainApp/Modules/Feats/CardCodeModule.cs` pointing to the shared helper.
- Ensure no breaking change to existing button custom IDs already posted in Discord messages (`copy-sharing-code:<sharingCode>`).

### 3. Apply `csharp-refactoring` Verification
- Because `DeckImageCreatorCollection` and `CopySharingCodeComponentInteraction` are consumed across `MainApp` (and soon `Tournament`), verify all references via `git grep` and run both `GitcgNetCord.MainApp.Tests` and `GitcgSkia.Tests`.
- No `#if` branches, generated partials, or reflection/config names reference these symbols today; double-check during implementation before moving.

### 4. Language Exception Documentation
- `MainApp`, `MatchTracker`, and `InternalApi` remain strictly English for all user-facing Discord interactions.
- Standalone `GitcgNetCord.Tournament` bot uses Vietnamese as its primary Discord user-facing language, and its broadcast Web UI defaults to Vietnamese with an English (`VI / EN`) toggle.

## Risks / Trade-offs

- **[Risk] Namespace ambiguity with `GitcgPainter.ImageCreators.Deck.DeckImageCreatorCollection`** -> *Mitigation:* `MainApp` already imports `GitcgSkia.ImageCreators.Deck.*`; ensure files do not simultaneously import `GitcgPainter.ImageCreators.Deck`.
- **[Risk] Existing Discord buttons stop working if `BaseCustomId` changes** -> *Mitigation:* Keep `BaseCustomId = "copy-sharing-code"` verbatim and cover with unit tests.
