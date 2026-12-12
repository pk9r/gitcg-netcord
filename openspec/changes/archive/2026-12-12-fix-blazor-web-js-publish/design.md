# Design

## Context

See `proposal.md` for the problem statement and root cause. In `.NET 11` SDK (`Microsoft.NET.Sdk.Web.ProjectSystem.targets`), `ResolveRequiredWebAssets` sets `RequiresAspNetWebAssets=true` only when `.razor` `Content` items exist during `ProcessFrameworkReferences` at `dotnet restore` time. Because `src/GitcgNetCord.MainApp/Dockerfile` runs `dotnet restore` with only `Directory.Packages.props` and `*.csproj` present before `COPY . .`, `Microsoft.AspNetCore.App.Internal.Assets` is omitted from `project.assets.json` and `nuget.g.targets`.

## Goals / Non-Goals

**Goals:**
- Ensure `dotnet restore` always includes `Microsoft.AspNetCore.App.Internal.Assets` when restoring `GitcgNetCord.MainApp.csproj`, including inside multi-stage Docker builds where `.razor` files are copied after `dotnet restore`.
- Serve `blazor.web.js` with fingerprinted immutable caching via `@Assets["_framework/blazor.web.js"]` in `App.razor` using the existing `app.MapStaticAssets()` endpoint pipeline.
- Verify the published container image in CI (`ci.yml`) so regressions in Docker static web asset generation fail PRs and releases automatically.

**Non-Goals:**
- Changing reverse proxy / `ForwardedHeadersOptions` behavior (tracked separately in Issue #52).
- Removing template `/` or `/api/` routes (tracked separately in Issue #53).
- Adding `app.UseStaticFiles()` alongside `app.MapStaticAssets()` (unnecessary because `MapStaticAssets()` already serves both non-fingerprinted and fingerprinted endpoints from `staticwebassets.endpoints.json`).

## Decisions

1. **Declare `<RequiresAspNetWebAssets>true</RequiresAspNetWebAssets>` in `GitcgNetCord.MainApp.csproj`**
   - *Rationale*: Explicitly signals to `ProcessFrameworkReferences` during `dotnet restore` that the project requires ASP.NET Core web framework assets (`Microsoft.AspNetCore.App.Internal.Assets`) even before `.razor` files are copied into the Docker build context. Preserves NuGet restore layer caching in `Dockerfile`.
   - *Alternatives considered*: Moving `COPY . .` before `dotnet restore` in `Dockerfile` (invalidates NuGet layer cache on any source edit) or removing `--no-restore` from `dotnet publish` (doubles restore work on every build).

2. **Use `@Assets["_framework/blazor.web.js"]` in `src/GitcgNetCord.MainApp/Components/App.razor`**
   - *Rationale*: Aligns `blazor.web.js` with `app.css` and `GitcgNetCord.MainApp.styles.css`, ensures fingerprinted `Cache-Control: max-age=31536000, immutable` delivery via `MapStaticAssets()`, and removes the `@* ReSharper disable Html.PathError *@` workaround. Both `_framework/blazor.web.js` and `_framework/blazor.web.<hash>.js` remain mapped and match `/_framework/*` reverse proxy allowlists.
   - *Alternatives considered*: Keeping `<script src="_framework/blazor.web.js"></script>` without `@Assets[...]` (works once `Internal.Assets` is restored, but skips immutable fingerprinting).

3. **Add a `docker-smoke` job in `.github/workflows/ci.yml`**
   - *Rationale*: Running `dotnet test` locally only tests `bin/` builds where `.razor` files are already on disk, which missed the multi-stage Docker restore-before-copy failure. Adding a `docker-smoke` job in `ci.yml` builds `src/GitcgNetCord.MainApp/Dockerfile` (without pushing) and extracts `/app/wwwroot/_framework/blazor.web.js` and `/app/GitcgNetCord.MainApp.staticwebassets.endpoints.json` via `docker create` + `docker cp` to assert the file and `_framework/blazor.web*` routes exist. Because `docker-release.yml` calls `ci.yml` in its `verify` job, releases are also gated automatically.
   - *Alternatives considered*: Running `dotnet publish` inside `dotnet test` (slows unit tests and does not exercise the `Dockerfile` multi-stage copy order).

## Risks / Trade-offs

- [CI runtime increases slightly due to `docker-smoke` job] → Run `docker-smoke` as an independent job in `ci.yml` in parallel with `build-and-test` so total PR wall-clock latency stays minimal.
- [Local Windows builds without Docker Desktop running cannot execute the Linux container build locally] → Validate the fix locally using both clean `dotnet publish` and a simulated restore-before-source-copy directory, then verify the real `ubuntu-latest` `docker-smoke` run on GitHub Actions PR CI.
