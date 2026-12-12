# Proposal

## Why

In the published `GitcgNetCord.MainApp` Docker image (`release-v3.3.0`), `/_framework/blazor.web.js` returns `404 Not Found` and `/app/wwwroot/_framework` is absent from the published output and static web asset endpoints manifest. Because `Dockerfile` runs `dotnet restore` before `COPY . .` (before `.razor` files exist in the container build context), `.NET 11` `ResolveRequiredWebAssets` evaluates `RequiresAspNetWebAssets` as `false` and omits `Microsoft.AspNetCore.App.Internal.Assets`, breaking Blazor Interactive Server on `/auth/hoyolab` in production (Issue #51).

## What Changes

- Explicitly enable `<RequiresAspNetWebAssets>true</RequiresAspNetWebAssets>` in `src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj` so `dotnet restore` always restores `Microsoft.AspNetCore.App.Internal.Assets` regardless of restore-layer file layout.
- Update `src/GitcgNetCord.MainApp/Components/App.razor` to reference `@Assets["_framework/blazor.web.js"]` consistently with other static web assets (`app.css` and `GitcgNetCord.MainApp.styles.css`), enabling fingerprinted immutable serving via `app.MapStaticAssets()`.
- Add a Docker container smoke check job in `.github/workflows/ci.yml` that builds the `MainApp` container image (without pushing) and verifies `/app/wwwroot/_framework/blazor.web.js` and `_framework/blazor.web*` endpoints in `/app/GitcgNetCord.MainApp.staticwebassets.endpoints.json`.

## Capabilities

### New Capabilities

### Modified Capabilities
- `hoyolab-web-auth`: Require published `MainApp` builds and container images to include and serve Blazor framework static web assets (`_framework/blazor.web.js` and fingerprinted variants) for Interactive Server `/auth/hoyolab`.

## Impact

- **Code & Build**: `src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj`, `src/GitcgNetCord.MainApp/Components/App.razor`
- **CI**: `.github/workflows/ci.yml` (adds Docker image build + asset verification smoke check; `docker-release.yml` continues to invoke `ci.yml` in its `verify` job)
- **Infrastructure**: No new databases, caches, or Aspire AppHost resources required.
