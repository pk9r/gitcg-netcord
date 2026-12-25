# Design

## Context

See [proposal.md](proposal.md) for motivation. Currently `src/GitcgNetCord.MainApp/Program.cs` configures `ForwardedHeadersOptions` inline with only `ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto`, leaving ASP.NET Core's default loopback-only `KnownIPNetworks` and `KnownProxies`. Because `MainApp` runs in a Docker container behind a reverse proxy on a bridge network (e.g., `172.18.0.0/16`), `UseForwardedHeaders()` ignores forwarded headers before `UseAntiforgery()` and `UseRateLimiter()`.

## Goals / Non-Goals

**Goals:**
- Provide a strongly typed, startup-validated `ForwardedProxyOptions` bound to configuration section `"ForwardedHeaders"`.
- Preserve ASP.NET Core's default loopback trust (`127.0.0.1`, `::1`) without calling `.Clear()`.
- Trust private RFC 1918 / IPv6 ULA subnets (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, `fc00::/7`) by default for zero-config Docker reverse proxy support, while allowing opt-out (`TrustPrivateNetworks = false`) for strict allowlist deployments.
- Use .NET 11 `System.Net.IPNetwork.TryParse` and `ForwardedHeadersOptions.KnownIPNetworks` (avoiding obsolete `KnownNetworks`).
- Verify behavior via unit tests and in-memory Kestrel HTTP pipeline tests simulating non-loopback proxy connections.

**Non-Goals:**
- Modifying Aspire AppHost or provisioning live Docker/PostgreSQL/Redis test infrastructure (tracked in Issue #58).
- Adding forwarded headers middleware to `GitcgNetCord.InternalApi` or `GitcgNetCord.MatchTracker` (neither serves public Blazor auth traffic).

## Decisions

1. **Dedicated `ForwardedProxyOptions` class in `src/GitcgNetCord.MainApp/Configuration/`**:
   - Naming the options class `ForwardedProxyOptions` avoids symbol collision with `Microsoft.AspNetCore.Builder.ForwardedHeadersOptions`.
   - `ConfigurationSectionName = "ForwardedHeaders"` aligns with ASP.NET Core conventions and environment variable prefixes (`ForwardedHeaders__*`).
   - Alternative considered: Binding `ForwardedHeadersOptions` directly from `IConfiguration`. Rejected because `IPNetwork` and `IPAddress` collections on ASP.NET Core's `ForwardedHeadersOptions` do not support string-to-CIDR/IP configuration binding or fail-fast DataAnnotations/`IValidatableObject` validation out of the box.

2. **Preserve loopback defaults and add private CIDRs conditionally**:
   - Do NOT call `options.KnownIPNetworks.Clear()` or `options.KnownProxies.Clear()`, preserving loopback trust (`127.0.0.1`, `::1`) for local Aspire / host-loopback reverse proxies.
   - When `TrustPrivateNetworks` is `true` (default), add `10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, and `fc00::/7` to `KnownIPNetworks`.
   - When `TrustPrivateNetworks` is `false`, only loopback defaults plus any explicitly configured `KnownIPNetworks` and `KnownProxies` are trusted.

3. **Validation via DataAnnotations + `IValidatableObject` + `ValidateOnStart`**:
   - `[Range(1, int.MaxValue)]` on `ForwardLimit` (default `1`).
   - `IValidatableObject.Validate` parses each non-empty entry in `KnownIPNetworks` via `System.Net.IPNetwork.TryParse` and `KnownProxies` via `System.Net.IPAddress.TryParse`, failing fast at startup on malformed configuration.
   - Note on `System.Net.IPNetwork.TryParse`: verify how `IPNetwork.TryParse` handles strict CIDR vs bare IP or whitespace; normalize/trim or reject invalid CIDR notation consistently.

4. **Registration in `Extensions.cs`**:
   - Register `ForwardedProxyOptions` via `.AddOptionsWithValidateOnStart<ForwardedProxyOptions>().BindConfiguration(ForwardedProxyOptions.ConfigurationSectionName).ValidateDataAnnotations()` inside a dedicated `AddForwardedHeadersConfiguration()` (or inside `AddAppServices()`), and configure `ForwardedHeadersOptions` via `IConfigureOptions<ForwardedHeadersOptions>` / `services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<ForwardedProxyOptions>>(...)` so both `Program.cs` and in-memory HTTP pipeline tests can reuse the exact same registration helper.

## Risks / Trade-offs

- **Trusting all RFC 1918 / ULA private networks by default** → Mitigated because `MainApp` container ports (`8080`/`8081`) are intended to remain unpublished behind a private network/reverse proxy (`Self-Hosting-and-Deployment.md`), and operators running multi-tenant or shared private networks can set `ForwardedHeaders__TrustPrivateNetworks=false` with explicit `KnownProxies`/`KnownIPNetworks`.
- **Single-hop `ForwardLimit = 1` default behind CDN + reverse proxy (e.g. Cloudflare -> Nginx -> MainApp)** → Mitigated by documenting `ForwardedHeaders__ForwardLimit` and `ForwardedHeaders__KnownIPNetworks__0` in `docs/wiki/Self-Hosting-and-Deployment.md`.
