## ADDED Requirements

### Requirement: Reverse Proxy Forwarded Headers Trust
The system SHALL process `X-Forwarded-For` and `X-Forwarded-Proto` headers only from trusted proxies, preserving loopback defaults and trusting private networks (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, `fc00::/7`) by default while supporting strict allowlist mode, explicit CIDR/IP allowlists, configurable hop limits, and fail-fast startup validation.

#### Scenario: Trusted Docker bridge proxy isolates rate-limit buckets and preserves HTTPS scheme
- **GIVEN** default forwarded-header configuration with private network trust enabled
- **WHEN** a reverse proxy at a Docker bridge IP (`172.18.0.2`) forwards requests to `/auth/hoyolab` with distinct `X-Forwarded-For` client IPs and `X-Forwarded-Proto: https`
- **THEN** the system SHALL resolve each client's `Connection.RemoteIpAddress` for `"hoyolab-web-auth"` rate-limit partitioning so one client exceeding the limit does not throttle another client, and SHALL recognize `Request.IsHttps` as `true`

#### Scenario: Untrusted public proxy headers are ignored
- **GIVEN** default forwarded-header configuration without the public IP in explicit allowlists
- **WHEN** a request arrives directly from an untrusted public IP (`203.0.113.10`) with spoofed `X-Forwarded-For` and `X-Forwarded-Proto: https` headers
- **THEN** the system SHALL ignore the forwarded headers, retain `203.0.113.10` as `Connection.RemoteIpAddress`, and leave `Request.IsHttps` as `false`

#### Scenario: Strict allowlist mode rejects unlisted private proxies
- **GIVEN** `ForwardedHeaders:TrustPrivateNetworks` is set to `false`
- **WHEN** an unlisted private IP (`172.18.0.2`) sends `X-Forwarded-For` and `X-Forwarded-Proto: https`
- **THEN** the system SHALL ignore those headers unless the proxy IP or its CIDR is explicitly listed in `KnownProxies` or `KnownIPNetworks`

#### Scenario: ForwardLimit caps processed proxy hops
- **GIVEN** `ForwardedHeaders:ForwardLimit` is configured as `1` (default) or `2` with trusted proxies
- **WHEN** a request passes through multiple proxy hops with comma-separated `X-Forwarded-For` entries
- **THEN** the system SHALL process at most `ForwardLimit` rightmost trusted proxy hops from `X-Forwarded-For`

#### Scenario: Invalid proxy configuration fails fast on startup
- **GIVEN** `ForwardedHeaders` configuration contains an invalid CIDR in `KnownIPNetworks`, an invalid IP in `KnownProxies`, or `ForwardLimit < 1`
- **WHEN** the application validates options on startup
- **THEN** startup validation SHALL fail immediately with a descriptive options validation error
