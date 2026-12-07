# Design

## Context

See `proposal.md` (Why) and the delta specs (`specs/hoyolab-web-auth/spec.md`, `specs/hoyolab-account-management/spec.md`) for motivation and externally observable requirements.

Currently, `GitcgNetCord.MainApp` already runs an ASP.NET Core web host alongside the NetCord Discord bot, connected to PostgreSQL (`HoyolabAccount` via `GitcgNetCord.Core`) and Redis (`IDistributedCache` / `HybridCache` wired by Aspire AppHost). On the `feat/hoyolab-password-login-poc` branch, Phase 1 verified live against HoYoLAB that:
1. Passport authentication runs on `https://sg-public-api.hoyolab.com/account/ma-passport/api/webLoginByPassword` (not `sg-act-public-api.hoyolab.com`).
2. GeeTest v3 (`retcode: -3101`, `X-Rpc-Aigis`, `mmt_type: 1`) requires `api_server: "api-na.geetest.com"` on the browser widget.
3. New-device logins trigger `retcode: -3239` with `X-Rpc-Verify` (`risk_ticket` + `verify_str.ticket` + `verify_type: "2"`), resolved via `/account/ma-verifier/api/createEmailCaptchaByActionTicket` and `/account/ma-verifier/api/verifyActionTicketPartly` (`verify_method: 2`) before retrying `webLoginByPassword` with `x-rpc-verify: {"risk_ticket":...}`.

## Goals / Non-Goals

**Goals:**
- Separate the solution into clean layers:
  - `HoyolabHttpClient`: Passport & Verifier HTTP operations (`WebLoginByPasswordAttemptAsync`, `GetActionTicketInfoAsync`, `CreateEmailCaptchaByActionTicketAsync`, `VerifyEmailOtpByActionTicketAsync`) keeping `sg-act-public-api.hoyolab.com` intact for TCG endpoints.
  - `GitcgNetCord.MainApp` Web Auth Domain & Session Services: `HoyolabWebAuthOptions`, `HoyolabWebAuthSessionStore` (Redis-backed one-time sessions & rate limiting), `HoyolabWebAuthCompletionService` (account persistence via `HoyolabAccountService` + Discord interaction update / DM fallback via `RestClient`).
  - `GitcgNetCord.MainApp` Endpoints & NetCord Modules: Minimal API routes + mobile-friendly HTML/JS (`/auth/hoyolab` and `/auth/hoyolab/api/*`) and NetCord `/hoyolab add` / `Add account` button interactions.
- Ensure zero database schema changes (no EF Core migrations required) and zero new Aspire AppHost resources.
- Enforce strict secret hygiene: passwords are never stored in Redis/PostgreSQL/Discord or logged; `ltoken_v2` is stored only in `HoyolabAccount.Token` upon completion (and held briefly in Redis only when multi-character selection is pending, then deleted immediately).

**Non-Goals:**
- Supporting Google/Apple/X/Facebook OAuth sign-in on the web page (those users continue using **Enter Token Manually**).
- Persisting `HoyolabAccount` passwords or implementing automatic background token refresh on expiration.
- Exposing a general-purpose web dashboard or multi-page SPA beyond the single-use linking flow.

## Decisions

### 1. Minimal API + Self-Contained HTML/JS over Blazor Interactive Server
- **Decision**: Implement the web authentication page (`GET /auth/hoyolab`) and JSON API endpoints (`POST /auth/hoyolab/api/login`, `POST /auth/hoyolab/api/send-email-otp`, `POST /auth/hoyolab/api/verify-email-otp`, `POST /auth/hoyolab/api/select-character`) as ASP.NET Core Minimal API endpoints with `Cache-Control: no-store`.
- **Rationale**: Phase 1 POC demonstrated that GeeTest v3's `gt.js` dynamically injects and mutates DOM/modal nodes, and mobile users often reach the endpoint through reverse proxies or tunnels where Blazor Interactive Server's SignalR WebSocket circuit adds fragility. Plain `fetch` + vanilla JS has zero circuit overhead and works identically across reverse proxies.
- **Alternatives Considered**: Blazor `@rendermode="InteractiveServer"` component with JS interop. Rejected because SignalR circuit state holds extra memory and risks DOM reconciliation conflicts with GeeTest v3.

### 2. Single-Use Session Storage via `IDistributedCache` (Redis) instead of `HybridCache`
- **Decision**: Store web auth sessions (`HoyolabWebAuthSession`) directly in `IDistributedCache` using cryptographically random 256-bit Base64Url session IDs (`RandomNumberGenerator.GetBytes(32)`) with `AbsoluteExpirationRelativeToNow` (default 5 minutes), and explicitly remove the key on completion (`RemoveAsync`).
- **Rationale**: `HybridCache` caches entries in both L1 (in-memory) and L2 (Redis) without deterministic cross-node immediate invalidation, whereas `IDistributedCache` (Redis, already registered by `builder.AddRedisDistributedCache("redis")` in `Program.cs`) provides immediate removal on consumption and atomic TTL enforcement.
- **Session State Contents**:
  - Created at Discord button click: `SessionId`, `DiscordUserId`, `ApplicationId`, `InteractionToken`, `InteractionCreatedAtUtc`, `DeviceId` (random UUID per session so `x-rpc-device_id` stays consistent across GeeTest + Email OTP retries), `State` (`PendingLogin` | `PendingCharacterSelection`), and `ExpiresAtUtc`.
  - During `PendingCharacterSelection` (only when `>= 2` Genshin characters exist): temporarily adds `HoyolabUserId`, `Token`, and `GameRecords` (`List<GameRecord>`), deleted immediately when the user picks a character or TTL expires. **Password is never written to Redis.**

### 3. Per-Session Device ID + Rate Limiting to Protect Shared Bot Egress IP
- **Decision**: Generate one fresh UUID `DeviceId` per web auth session (rather than the legacy hardcoded `0876c024-...` GUID) and enforce sliding/fixed-window rate limiting on both `DiscordUserId` (e.g., max 5 sessions / 10 login attempts per 10 minutes via `IDistributedCache`) and HTTP endpoint requests (ASP.NET Core `AddRateLimiter` fixed window per client IP after `UseForwardedHeaders`).
- **Rationale**: `MainApp` and `MatchTracker` share the server's outbound IP for HoYoLAB TCG polling. Bounding login traffic prevents abuse and protects existing polling workers from IP-level throttling.
- **Alternatives Considered**: Persisting a `DeviceId` column per `HoyolabAccount` in PostgreSQL. Deferred because `HoyolabAccount` already authenticates TCG APIs purely with `ltuid_v2`/`ltoken_v2` cookies, and avoiding a DB migration keeps deployment zero-downtime.

### 4. Backward-Compatible Discord Entry Point (`HoyolabWebAuthOptions.PublicBaseUrl`)
- **Decision**: Bind `HoyolabWebAuthOptions` (`PublicBaseUrl`, `SessionTtlMinutes = 5`, `MaxLoginAttemptsPerSession = 5`, `UserRateLimitMaxAttempts = 10`, `UserRateLimitWindowMinutes = 10`) in `MainApp`.
  - When `PublicBaseUrl` is a valid absolute URI: `/hoyolab add` and the `Add account` button on `/hoyolab list` send an ephemeral English message with `[ Login with Password (Web) ]` (custom button ID) and `[ Enter Token Manually ]` (opens the existing modal). Clicking `[ Login with Password (Web) ]` creates the Redis session and updates that ephemeral message with a clickable Discord `Link` button (`https://<PublicBaseUrl>/auth/hoyolab?session=...`) and expiry note.
  - When `PublicBaseUrl` is null/empty: both entry points fall back directly to opening the existing `ltuid_v2`/`ltoken_v2` modal, preserving 100% existing behavior for self-hosters without a public web domain.

### 5. Post-Web Discord Notification (`ModifyInteractionResponseAsync` with DM Fallback)
- **Decision**: After `HoyolabAccountService.AddHoyolabAccountAsync` saves the account, `HoyolabWebAuthCompletionService` builds the confirmation embed and `[ Enable Daily Snapshot ]` / `[ No, Maybe Later ]` buttons via `HoyolabAccountResponseHelper.CreateAccountAddedResponse` and:
  1. Attempts `RestClient.ModifyInteractionResponseAsync(session.ApplicationId, session.InteractionToken, ...)` to update the original ephemeral Discord message seamlessly (valid for 15 minutes).
  2. If `ModifyInteractionResponseAsync` fails (e.g., 15-minute token expired or `404`/`401` `RestException`), falls back to `RestClient.GetDMChannelAsync(session.DiscordUserId)` + `dmChannel.SendMessageAsync(...)`.
  3. If DM delivery also fails (user disabled server DMs), logs a warning and returns `discordNotified: false` to the web UI so the user still sees that their account was linked and can run `/hoyolab list` or `/card-snapshot` in Discord.

### 6. Reverse Proxy Support & Phase 1 POC Removal
- **Decision**: Enable `app.UseForwardedHeaders()` (`ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto`) in `Program.cs` before routing/rate-limiting so public HTTPS reverse proxies preserve client IP and scheme, and remove `HoyolabAuthPocOptions` and `HoyolabAuthPocEndpoints` (`/poc/hoyolab-login`) as part of this change.
- **Rationale**: Removing `/poc/hoyolab-login` avoids keeping duplicate unauthenticated login endpoints once the session-gated `/auth/hoyolab` flow is in place.

## Risks / Trade-offs

- **[HoYoLAB Anti-Bot / Shared IP Risk]** → Rate-limit per `DiscordUserId` and per IP, generate per-session `x-rpc-device_id`, and allow disabling web auth simply by leaving `HoyolabWebAuth:PublicBaseUrl` unset.
- **[Reverse Proxy Spoofing of `X-Forwarded-For`]** → Configure `KnownNetworks` / `KnownProxies` (or default loopback/Docker bridge behavior documented in deployment notes) and pair IP rate limiting with Discord-authenticated `DiscordUserId` rate limits in Redis (which cannot be spoofed by headers).
- **[Google / Apple / Social Accounts]** → Users without a HoYoverse password cannot use `webLoginByPassword`; mitigated by keeping `[ Enter Token Manually ]` side-by-side and noting this in the Discord prompt and web page.
- **[Discord 15-Minute Interaction Token Expiry or Closed DMs]** → Mitigated by the `ModifyInteractionResponseAsync` -> DM fallback -> web UI confirmation fallback chain, ensuring the linked account in PostgreSQL is never lost if notification delivery fails.

## Migration Plan

1. **No database migrations**: No EF Core schema changes are introduced.
2. **Configuration**: Operators wishing to enable the web flow set `HoyolabWebAuth__PublicBaseUrl=https://your-domain.example` (or via OpenBao `HoyolabWebAuth:PublicBaseUrl`); existing deployments without this setting continue using the manual token modal unchanged.
3. **Rollback**: Clearing `HoyolabWebAuth:PublicBaseUrl` immediately reverts `/hoyolab add` and `Add account` to the manual modal without redeploying code or rolling back database state.
