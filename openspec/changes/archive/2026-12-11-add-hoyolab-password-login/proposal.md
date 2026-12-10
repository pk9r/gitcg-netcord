# Proposal

## Why

Mobile and non-technical players currently have to inspect browser developer tools on desktop to extract `ltuid_v2` and `ltoken_v2` cookies before linking their HoYoLAB account via `/hoyolab add`, which is a major onboarding barrier. Phase 1 POC verification confirmed that logging in via HoYoLAB's passport endpoint (`https://sg-public-api.hoyolab.com/account/ma-passport/api/webLoginByPassword`) with interactive GeeTest v3 (`x-rpc-aigis`) and New-Device Email OTP (`x-rpc-verify`) works reliably from a web browser on mobile.

## What Changes

- Update `/hoyolab add` and the `Add account` button on `/hoyolab list` to present an ephemeral English choice between **Login with Password (Web)** and **Enter Token Manually** (opening the existing `ltuid_v2`/`ltoken_v2` modal, needed for Google/Apple/social logins) whenever `HoyolabWebAuth:PublicBaseUrl` is configured; fall back directly to opening the manual token modal when `PublicBaseUrl` is not configured.
- Add a one-time, short-lived Redis-backed Blazor Interactive Server authentication page (`/auth/hoyolab`, styled with Microsoft Fluent UI Blazor v5) where the user enters HoYoLAB username/email and password in a browser (never passing passwords through Discord APIs), completes GeeTest v3 (`api_server: "api-na.geetest.com"` via isolated JS interop) and Email OTP verification when challenged, selects a Genshin Impact character if multiple exist, and persists the resulting `ltuid_v2` / `ltoken_v2` via `HoyolabAccountService`.
- Automatically notify the user back on Discord upon web completion by updating the original Discord interaction message (or falling back to a Discord DM if the interaction token expired) with the account confirmation embed and `[ Enable Daily Snapshot ]` / `[ No, Maybe Later ]` buttons.
- Add per-user and per-session rate limiting, `UseForwardedHeaders` reverse-proxy support, and strict zero-secret logging/caching hygiene (`Cache-Control: no-store`, transient RAM password handling only).
- Remove the Phase 1 temporary POC endpoints and options (`HoyolabAuthPocOptions`, `HoyolabAuthPocEndpoints` at `/poc/hoyolab-login`).

## Capabilities

### New Capabilities
- `hoyolab-web-auth`: One-time Redis-backed web authentication session lifecycle, HoYoLAB passport login exchange (`webLoginByPassword`) with GeeTest v3 (`x-rpc-aigis`) and New-Device Email OTP (`x-rpc-verify`) verification, web-side character selection, rate limiting, and transient credential hygiene.

### Modified Capabilities
- `hoyolab-account-management`: `/hoyolab add` and the `Add account` button offer the web password login option alongside manual token entry when `PublicBaseUrl` is configured, and web-completed account links deliver the Discord confirmation embed and Daily Snapshot onboarding prompt via original interaction update or DM fallback.

## Impact

- **Infrastructure**: No new database tables, EF Core migrations, or Aspire AppHost resources are required; reuses the existing PostgreSQL (`HoyolabAccount`) and Redis (`IDistributedCache`) resources. Requires configuring `HoyolabWebAuth:PublicBaseUrl` (HTTPS) and reverse-proxy forwarded headers + WebSocket support (`/_blazor`) when exposing the web login route publicly.
- **Projects**: `HoyolabHttpClient` (passport/verifier client hardening), `Directory.Packages.props` & `GitcgNetCord.MainApp` (`Microsoft.FluentUI.AspNetCore.Components` & `Icons` `5.1.0`, options, Redis session store, Blazor Interactive Server + Fluent UI v5 auth layout/components, GeeTest JS interop, Discord interaction/button wiring, removal of `/poc/hoyolab-login` and legacy Minimal API auth endpoints), `tests/GitcgNetCord.MainApp.Tests` (unit/component tests), and `docs/wiki`.
- **External APIs**: `https://sg-public-api.hoyolab.com/account/ma-passport/api/webLoginByPassword`, `/account/ma-verifier/api/*`, `https://static.geetest.com/static/tools/gt.js`, and Discord REST (`ModifyInteractionResponseAsync` / `GetDMChannelAsync`).
