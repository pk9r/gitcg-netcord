# hoyolab-web-auth Specification

## Purpose

Enables Discord users to link their HoYoLAB accounts via a short-lived, one-time web login session supporting HoYoverse password authentication, interactive GeeTest v3 CAPTCHA, and New-Device Email OTP verification without manually extracting browser cookies or transmitting passwords through Discord.

## Requirements

### Requirement: One-Time Web Auth Session Lifecycle
The system SHALL issue a cryptographically random, single-use web authentication session stored in Redis with a configurable short TTL (default 5 minutes) bound to the requesting Discord user, and SHALL reject expired, unknown, or already-consumed sessions.

#### Scenario: User opens valid unconsumed session link
- **GIVEN** a Discord user generated a web authentication link that has not expired or been consumed
- **WHEN** the user opens the web login page with that session token
- **THEN** the system SHALL render the login form in English with a security notice stating that credentials are used transiently in memory and never stored, and SHALL return `Cache-Control: no-store` headers

#### Scenario: User opens expired or unknown session link
- **GIVEN** a session token has expired past its TTL or does not exist in Redis
- **WHEN** the user opens `/auth/hoyolab` or attempts any login/verification step with that session token
- **THEN** the system SHALL display only the expired-session notice in English instructing the user to generate a new link from Discord without rendering or flashing the credential login form, and SHALL reject any subsequent action for that session token

#### Scenario: Session is consumed after account linking completes
- **GIVEN** a web authentication session successfully links a Genshin Impact character to the user's Discord profile
- **WHEN** the session link or any login/verification step for that session is accessed again
- **THEN** the system SHALL reject the replay attempt because the session has been invalidated

### Requirement: HoYoLAB Password Exchange with GeeTest and Email OTP
The system SHALL forward HoYoLAB credentials transiently in memory to `https://sg-public-api.hoyolab.com/account/ma-passport/api/webLoginByPassword` using a session-scoped `x-rpc-device_id` and handle interactive GeeTest v3 (`x-rpc-aigis`) and New-Device Email OTP (`x-rpc-verify`) challenges before verifying game records.

#### Scenario: Login triggers GeeTest v3 challenge
- **GIVEN** an active web login session submits a HoYoLAB username/email and password
- **WHEN** HoYoLAB responds with `retcode: -3101` and an `X-Rpc-Aigis` GeeTest challenge
- **THEN** the web page SHALL render the GeeTest v3 widget configured with `api_server: "api-na.geetest.com"` so the user can solve it manually and resubmit with the `x-rpc-aigis` solution header using the same `x-rpc-device_id`

#### Scenario: Login triggers New-Device Email OTP verification
- **GIVEN** HoYoLAB responds with `retcode: -3239` or an `X-Rpc-Verify` challenge containing `risk_ticket` and `verify_str`
- **WHEN** the session requests an email verification code and the user submits the received OTP code
- **THEN** the system SHALL request the email OTP via `/account/ma-verifier/api/createEmailCaptchaByActionTicket`, verify it via `/account/ma-verifier/api/verifyActionTicketPartly` (`verify_method: 2`), and retry `webLoginByPassword` with the `x-rpc-verify` `risk_ticket` header

#### Scenario: Login rejected due to invalid credentials or zero Genshin characters
- **GIVEN** HoYoLAB rejects the credentials or returns zero Genshin Impact characters (`GameId == 2`) from `GetGameRecordCardAsync`
- **WHEN** the response is processed
- **THEN** the system SHALL display an English error message without persisting any account or consuming the session prematurely on retryable credential errors

### Requirement: Web Character Selection and Account Persistence
The system SHALL link the Genshin Impact character automatically when only one character exists on the HoYoLAB account, or present an interactive character selector on the web page when two or more Genshin Impact characters exist, annotating already-linked UIDs.

#### Scenario: Single Genshin character auto-linked from web
- **GIVEN** a HoYoLAB login succeeds and `GetGameRecordCardAsync` returns exactly one Genshin Impact character
- **WHEN** the login completion step runs
- **THEN** the system SHALL persist `ltuid_v2`, `ltoken_v2`, `GameRoleId`, and `Region` via `HoyolabAccountService`, invalidate the session, and display a confirmation screen instructing the user to return to Discord

#### Scenario: Multiple Genshin characters require selection on web
- **GIVEN** a HoYoLAB login succeeds and `GetGameRecordCardAsync` returns two or more Genshin Impact characters
- **WHEN** the response is returned to the web UI
- **THEN** the system SHALL cache only the temporary `HoyolabAuthorize` and character list (never the password) in the session and render the character options on the web page, marking any UID already linked to the user with `[Already Linked - Select to update token]`

#### Scenario: User submits selected character on web
- **GIVEN** the web page is displaying multiple Genshin Impact characters for an active session
- **WHEN** the user selects a character and confirms
- **THEN** the system SHALL save or update that character via `HoyolabAccountService`, invalidate the session, and trigger the Discord completion notification

### Requirement: Auth Rate Limiting and Credential Hygiene
The system SHALL enforce rate limits on web authentication attempts and SHALL ensure passwords, raw `ltoken_v2` values, and auth cookies are never persisted to the database, written to logs/telemetry, or cached in browser history.

#### Scenario: Excessive login attempts are rate-limited
- **GIVEN** a Discord user or client exceeds the configured authentication attempt limit within the rate-limit window
- **WHEN** a new web login session or login attempt is requested
- **THEN** the system SHALL reject the request with an English rate-limit notice before calling HoYoLAB APIs

#### Scenario: No secrets logged or persisted outside authorized token storage
- **GIVEN** a user submits credentials through the web login page
- **WHEN** any login or verification step succeeds or fails
- **THEN** application logs and rendered component state SHALL NOT retain or expose plaintext or encrypted passwords, `ltoken_v2`, or raw `Set-Cookie` values, and the initial HTTP response for `/auth/hoyolab` SHALL include `Cache-Control: no-store`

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
