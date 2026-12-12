# Tasks

## 1. MainApp Project & Blazor Asset Configuration

- [x] 1.1 Add `<RequiresAspNetWebAssets>true</RequiresAspNetWebAssets>` to `src/GitcgNetCord.MainApp/GitcgNetCord.MainApp.csproj` and verify a clean restore-before-source-copy `dotnet publish --no-restore` simulation emits `wwwroot/_framework/blazor.web.js` and `_framework/blazor.web*` routes in `GitcgNetCord.MainApp.staticwebassets.endpoints.json`.
- [x] 1.2 Update `src/GitcgNetCord.MainApp/Components/App.razor` to reference `@Assets["_framework/blazor.web.js"]` (removing the `@* ReSharper disable Html.PathError *@` workaround) and verify the published HTML/endpoints manifest resolves the fingerprinted `_framework/blazor.web.<hash>.js` asset.

## 2. CI Smoke Check & Regression Verification

- [x] 2.1 Add a `docker-smoke` job in `.github/workflows/ci.yml` that builds `src/GitcgNetCord.MainApp/Dockerfile` (without pushing) and verifies `/app/wwwroot/_framework/blazor.web.js` and `_framework/blazor.web.js` + fingerprinted `_framework/blazor.web.*.js` routes exist in `/app/GitcgNetCord.MainApp.staticwebassets.endpoints.json`.
- [x] 2.2 Run `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` (after `dotnet build` with no warnings/errors) and verify all tests pass.

## Workflow follow-up

- Commit the changes on branch `fix/blazor-web-js-publish`, push, and open a PR targeting `dev` with `Closes #51` so GitHub Actions executes `build-and-test` and `docker-smoke`.
- Archive the change with `/openspec-archive-change` once CI passes and review requirements are satisfied.
