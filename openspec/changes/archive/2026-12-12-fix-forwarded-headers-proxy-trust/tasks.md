# Tasks

## 1. Configuration & Middleware Registration

- [x] 1.1 Create `ForwardedProxyOptions` in `src/GitcgNetCord.MainApp/Configuration/ForwardedProxyOptions.cs` with `ConfigurationSectionName = "ForwardedHeaders"`, `TrustPrivateNetworks` (default `true`), `KnownIPNetworks`, `KnownProxies`, `ForwardLimit` (default `1`), DataAnnotations, and `IValidatableObject` validation (`System.Net.IPNetwork.TryParse`, `System.Net.IPAddress.TryParse`), and verify unit tests for defaults, binding, and validation failures pass.
- [x] 1.2 Add `AddForwardedHeadersConfiguration` (and `AddHoyolabWebAuthRateLimiter` or reuse helper) in `src/GitcgNetCord.MainApp/Extensions/Extensions.cs` using `.AddOptionsWithValidateOnStart<ForwardedProxyOptions>()` to configure `Microsoft.AspNetCore.Builder.ForwardedHeadersOptions` (`KnownIPNetworks`, `KnownProxies`, `ForwardLimit`, preserving default loopback entries), update `src/GitcgNetCord.MainApp/Program.cs` to use it while keeping `app.UseForwardedHeaders()` before `app.UseAntiforgery()` and `app.UseRateLimiter()`, and verify in-memory HTTP pipeline tests pass.

## 2. Documentation & Verification

- [x] 2.1 Document `ForwardedHeaders__TrustPrivateNetworks`, `ForwardedHeaders__KnownIPNetworks__0`, `ForwardedHeaders__KnownProxies__0`, and `ForwardedHeaders__ForwardLimit` plus multi-hop and strict allowlist reverse proxy guidance in `docs/wiki/Self-Hosting-and-Deployment.md` and confirm formatting and accuracy against `ForwardedProxyOptions`.
- [x] 2.2 Run `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` and `dotnet build GitcgNetCord.slnx --configuration Release` and verify all tests and release builds pass cleanly.

## Workflow follow-up

- Sync the delta spec to `openspec/specs/hoyolab-web-auth/spec.md` and archive the change once implementation and tests are complete.
- Live Docker/Aspire E2E verification behind an actual reverse proxy container remains tracked under Issue #58.
