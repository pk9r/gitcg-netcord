## 1. Move `DeckImageCreatorCollection` to `GitcgSkia`

- [ ] 1.1 Add `src/GitcgSkia/ImageCreators/Deck/DeckImageCreatorCollection.cs` and uncomment `.AddTransient<DeckImageCreatorCollection>()` in `src/GitcgSkia/Extensions/ServiceCollectionExtensions.cs`.
- [ ] 1.2 Remove `src/GitcgNetCord.MainApp/Models/DeckImageCreatorCollection.cs` and remove the duplicate registration in `src/GitcgNetCord.MainApp/Extensions/Extensions.cs`.
- [ ] 1.3 Update `MainApp` call sites to import `GitcgSkia.ImageCreators.Deck` (`DashboardComponentInteraction.cs`, `SelectDecksComponentInteraction.cs`, `DeckSlashCommand.cs`, `CardCodeGatewayHandler.cs`, `DeckEditorPlugin.cs`).

## 2. Move `CopySharingCodeComponentInteraction` to `GitcgNetCord.Core`

- [ ] 2.1 Move `CopySharingCodeComponentInteraction` to `src/GitcgNetCord.Core/` keeping `BaseCustomId = "copy-sharing-code"` and adding optional `label = "Copy sharing code"` parameter on `CreateCopySharingCodeButton(...)`.
- [ ] 2.2 Update `MainApp` imports and `CardCodeModule.cs` registration to reference the `GitcgNetCord.Core` helper.

## 3. Verification & Unit Tests

- [ ] 3.1 Add focused unit tests covering:
  - DI resolution of `DeckImageCreatorCollection` via `AddGitcgSkia()` alone.
  - `CopySharingCodeComponentInteraction.GetCustomId` and `CreateCopySharingCodeButton` default English label and custom Vietnamese label.
- [ ] 3.2 Run scoped xUnit test suites:
  - `dotnet test tests/GitcgSkia.Tests/GitcgSkia.Tests.csproj`
  - `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj`
