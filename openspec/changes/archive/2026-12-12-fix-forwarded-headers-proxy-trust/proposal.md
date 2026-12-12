# Proposal

## Why

In `GitcgNetCord.MainApp`, `ForwardedHeadersOptions` currently enables `X-Forwarded-For` and `X-Forwarded-Proto` without expanding ASP.NET Core's default loopback-only `KnownIPNetworks` / `KnownProxies`. When `MainApp` runs behind a containerized reverse proxy on a Docker bridge network (e.g., `172.18.0.0/16`), forwarded headers are ignored, collapsing all public `/auth/hoyolab` clients into the proxy container's `"hoyolab-web-auth"` rate-limit bucket and leaving `HttpContext.Request.IsHttps` as `false` (preventing `Secure` antiforgery cookie behavior).

## What Changes

- Add `ForwardedProxyOptions` (`ConfigurationSectionName = "ForwardedHeaders"`) with `TrustPrivateNetworks` (default `true`), `KnownIPNetworks` (CIDR list), `KnownProxies` (IP list), and `ForwardLimit` (default `1`), validated at startup via DataAnnotations and `IValidatableObject`.
- Configure `Microsoft.AspNetCore.Builder.ForwardedHeadersOptions` in `Extensions.cs` using `.AddOptionsWithValidateOnStart<ForwardedProxyOptions>()` while preserving default loopback entries, optionally adding private/Docker CIDRs (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, `fc00::/7`), and applying `KnownIPNetworks`, `KnownProxies`, and `ForwardLimit`.
- Update `Program.cs` to remove the inline loopback-only `ForwardedHeadersOptions` configuration while keeping `app.UseForwardedHeaders()` before `app.UseAntiforgery()` and `app.UseRateLimiter()`.
- Add unit tests for `ForwardedProxyOptions` binding and fail-fast validation, plus in-memory HTTP pipeline tests covering Docker bridge proxy forwarding, untrusted public IP rejection, strict allowlist mode (`TrustPrivateNetworks = false`), and `ForwardLimit` enforcement.
- Document `ForwardedHeaders__*` environment variables and multi-hop / strict allowlist reverse proxy guidance in `docs/wiki/Self-Hosting-and-Deployment.md`.

## Capabilities

### New Capabilities

### Modified Capabilities
- `hoyolab-web-auth`: Trust configurable reverse proxy CIDRs/IPs and private/Docker networks by default for `X-Forwarded-For` and `X-Forwarded-Proto` so per-client IP rate limiting and HTTPS scheme awareness function behind containerized reverse proxies.

## Impact

- Affected code: `src/GitcgNetCord.MainApp/Configuration/ForwardedProxyOptions.cs`, `src/GitcgNetCord.MainApp/Extensions/Extensions.cs`, `src/GitcgNetCord.MainApp/Program.cs`, `tests/GitcgNetCord.MainApp.Tests/`, and `docs/wiki/Self-Hosting-and-Deployment.md`.
- Infrastructure: No new databases, caches, or Aspire AppHost resources are required.
