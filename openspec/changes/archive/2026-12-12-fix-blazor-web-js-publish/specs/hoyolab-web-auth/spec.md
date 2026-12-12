# Spec Delta

## ADDED Requirements

### Requirement: Published Blazor Framework Asset Availability
Published `MainApp` build outputs and production container images SHALL include and serve the Blazor framework script (`_framework/blazor.web.js` and its fingerprinted asset variant) so that Interactive Server circuits initialize on `/auth/hoyolab`.

#### Scenario: Containerized publish restores and emits Blazor framework assets
- **GIVEN** the `MainApp` container image is built using the multi-stage `Dockerfile` where `dotnet restore` executes before full source files are copied
- **WHEN** the container image is published
- **THEN** `/app/wwwroot/_framework/blazor.web.js` SHALL exist in the published image and `/app/GitcgNetCord.MainApp.staticwebassets.endpoints.json` SHALL contain endpoint mappings for `_framework/blazor.web.js` and its fingerprinted variant

#### Scenario: Auth page references fingerprinted Blazor script via static asset mapping
- **GIVEN** a user requests `/auth/hoyolab` from a published `MainApp` instance
- **WHEN** the HTML document renders
- **THEN** the rendered script tag SHALL resolve `_framework/blazor.web.js` through the static web asset manifest (`@Assets`) and the static asset endpoint SHALL serve the script successfully without returning `404`
