# Design

## Context

See `proposal.md` (Why) and the delta specs (`specs/hoyolab-web-auth/spec.md`, `specs/hoyolab-account-management/spec.md`) for motivation and externally observable requirements.

Currently, `GitcgNetCord.MainApp` already runs an ASP.NET Core web host with Blazor Interactive Server (`AddRazorComponents().AddInteractiveServerComponents()`) alongside the NetCord Discord bot, connected to PostgreSQL (`HoyolabAccount` via `GitcgNetCord.Core`) and Redis (`IDistributedCache` wired by Aspire AppHost). Phase 1 verified live against HoYoLAB that:
1. Passport authentication runs on `https://sg-public-api.hoyolab.com/account/ma-passport/api/webLoginByPassword` (not `sg-act-public-api.hoyolab.com`).
2. GeeTest v3 (`retcode: -3101`, `X-Rpc-Aigis`, `mmt_type: 1`) requires `api_server: "api-na.geetest.com"` on the browser widget.
3. New-device logins trigger `retcode: -3239` with `X-Rpc-Verify` (`risk_ticket` + `verify_str.ticket` + `verify_type: "2"`), resolved via `/account/ma-verifier/api/createEmailCaptchaByActionTicket` and `/account/ma-verifier/api/verifyActionTicketPartly` (`verify_method: 2`) before retrying `webLoginByPassword` with `x-rpc-verify: {"risk_ticket":...}`.

## Goals / Non-Goals

**Goals:**
- Separate the solution into clean layers:
  - `HoyolabHttpClient`: Passport & Verifier HTTP operations (`WebLoginByPasswordAttemptAsync`, `GetActionTicketInfoAsync`, `CreateEmailCaptchaByActionTicketAsync`, `VerifyEmailOtpByActionTicketAsync`) keeping `sg-act-public-api.hoyolab.com` intact for TCG endpoints.
  - `GitcgNetCord.MainApp` Web Auth Domain & Session Services: `HoyolabWebAuthOptions`, `HoyolabWebAuthSessionStore` (Redis-backed one-time sessions & rate limiting), `HoyolabWebAuthCompletionService` (account persistence via `HoyolabAccountService` + Discord interaction update / DM fallback via `RestClient`).
  - `GitcgNetCord.MainApp` Blazor Interactive Server + Microsoft Fluent UI Blazor v5 UI (`AuthLayout.razor`, `Pages/HoyolabLogin.razor`, `Auth/GeetestWidget.razor`, `Auth/EmailOtpStep.razor`, `Auth/CharacterSelectorStep.razor`, `wwwroot/js/hoyolab-geetest.js`) and NetCord `/hoyolab add` / `Add account` button interactions.
- Ensure zero database schema changes (no EF Core migrations required) and zero new Aspire AppHost resources.
- Enforce strict secret hygiene: passwords live only transiently in the Blazor circuit / request scope (cleared on completion and `IDisposable.Dispose()`), are never stored in Redis/PostgreSQL/Discord or logged; `ltoken_v2` is stored only in `HoyolabAccount.Token` upon completion (and held briefly in Redis only when multi-character selection is pending, then deleted immediately).

**Non-Goals:**
- Supporting Google/Apple/X/Facebook OAuth sign-in on the web page (those users continue using **Enter Token Manually**).
- Persisting `HoyolabAccount` passwords or implementing automatic background token refresh on expiration.
- Exposing a general-purpose web admin portal beyond the single-use linking flow (though `<FluentProviders>` is placed cleanly in `MainLayout.razor` and `AuthLayout.razor` for future Blazor pages).

## Decisions

### 1. Blazor Interactive Server + Microsoft Fluent UI Blazor v5 with Isolated GeeTest JS Interop
- **Decision**: Implement `/auth/hoyolab` as a Blazor Interactive Server page (`Pages/HoyolabLogin.razor`) using `Microsoft.FluentUI.AspNetCore.Components` & `Microsoft.FluentUI.AspNetCore.Components.Icons` (`5.1.0`), removing the temporary Minimal API JSON endpoints (`/auth/hoyolab/api/*`).
- **Component & Layout Structure**:
  - `Program.cs` registers `builder.Services.AddFluentUIComponents()`, and `Components/App.razor` includes Fluent UI v5 CSS (`reboot.css`, `Microsoft.FluentUI.AspNetCore.Components.bundle.scp.css`), `<body data-theme="system" no-fuib-style>` (disabling `default-fuib.css`'s `body { height: 100dvh; overflow: hidden; }` viewport lock so mobile browsers scroll natively), `<meta name="viewport" content="width=device-width, initial-scale=1.0, interactive-widget=resizes-content"/>`, plus dark-mode anti-flash, `min-height: 100dvh; overflow-x: clip;`, and shared `#blazor-error-ui` (`display: none;` + dark-mode readable `#1f1f1f` text) rules in `wwwroot/app.css`.
  - `MainLayout.razor` wraps `@Body` in `<FluentProviders>` for standard pages.
  - `AuthLayout.razor` provides a minimal, mobile-first centered layout wrapped in `<FluentProviders>` with system/dark theme styling (`prefers-color-scheme`), compact padding on small screens (`<= 480px`), and no navigation chrome.
  - `HoyolabLogin.razor` (`@page "/auth/hoyolab"`, `@layout AuthLayout`) uses `EditForm` + `DataAnnotationsValidator`, `FluentTextInput` (with `TextInputType.Password` and `FluentTextInput.HidePasswordToggle`), `FluentButton` (with `Loading`), `FluentCard`, `FluentMessageBar`, `FluentSpinner`, and child components:
    - `EmailOtpStep.razor`: OTP code `EditForm` + resend button + masked email hint (`MaskedEmail`).
    - `CharacterSelectorStep.razor`: `FluentRadioGroup<string>` / `FluentRadio` listing Genshin characters with `[Already Linked - Select to update token]` annotation.
    - `GeetestWidget.razor` (`IAsyncDisposable`): Renders an empty, isolated `<div id="@_containerId">` whose children Blazor never touches, loads `https://static.geetest.com/static/tools/gt.js` via `wwwroot/js/hoyolab-geetest.js`, initializes `initGeetest` with `api_server: "api-na.geetest.com"`, and invokes `[JSInvokable]` on a `DotNetObjectReference<GeetestWidget>` when solved.
- **Prerender, State Hand-off & Cache Hygiene**: During SSR prerender (`[CascadingParameter] HttpContext? HttpContext` is non-null), `HoyolabLogin.razor` sets `Cache-Control: no-store, no-cache, must-revalidate`, checks `HoyolabWebAuthOptions.TryGetPublicBaseUri(out _)`, and performs read-only `GetSessionAsync(SessionId)` without mutating attempt counters or running JS interop. To avoid re-querying Redis and flashing the credential form when the InteractiveServer SignalR circuit attaches, `HoyolabLogin.razor` defaults `_stage` to `AuthStage.Loading` (showing a neutral `FluentSpinner` outside the login form and privacy notice) and persists the non-secret `WebAuthPageLoadResult` (`InitialLoadResult`) plus its `SessionId` across prerendering via `[PersistentState]`. The circuit applies the persisted result synchronously on attach, reloads if `SessionId` changes within the circuit, and still re-validates session existence atomically in Redis on any login submit, OTP, or character-selection action.
- **Alternatives Considered**: Minimal API + embedded HTML/JS string (used in Phase 1 POC and initial Phase 2). Superseded to leverage `MainApp`'s built-in Blazor Interactive Server runtime, Fluent UI v5 component consistency, `EditForm`/DataAnnotations validation, and modular `.razor` components without maintaining duplicate JSON DTO endpoints.

### 2. Single-Use Session Storage via `IDistributedCache` (Redis) instead of `HybridCache`
- **Decision**: Store web auth sessions (`HoyolabWebAuthSession`) directly in `IDistributedCache` using cryptographically random 256-bit Base64Url session IDs (`RandomNumberGenerator.GetBytes(32)`) with `AbsoluteExpirationRelativeToNow` (default 5 minutes), and explicitly remove the key on completion (`RemoveAsync`).
- **Rationale**: `HybridCache` caches entries in both L1 (in-memory) and L2 (Redis) without deterministic cross-node immediate invalidation, whereas `IDistributedCache` (Redis, already registered by `builder.AddRedisDistributedCache("redis")` in `Program.cs`) provides immediate removal on consumption and atomic TTL enforcement.
- **Session State Contents**:
  - Created at Discord button click: `SessionId`, `DiscordUserId`, `ApplicationId`, `InteractionToken`, `InteractionCreatedAtUtc`, `DeviceId` (random UUID per session so `x-rpc-device_id` stays consistent across GeeTest + Email OTP retries), `State` (`PendingLogin` | `PendingCharacterSelection`), and `ExpiresAtUtc`.
  - During `PendingCharacterSelection` (only when `>= 2` Genshin characters exist): temporarily adds `HoyolabUserId`, `Token`, and `GameRecords` (`List<GameRecord>`), deleted immediately when the user picks a character or TTL expires. **Password is never written to Redis.**

### 3. Per-Session Device ID + Layered Rate Limiting to Protect Shared Bot Egress IP
- **Decision**: Generate one fresh UUID `DeviceId` per web auth session (rather than the legacy hardcoded `0876c024-...` GUID) and enforce rate limiting at two layers:
  1. ASP.NET Core `AddRateLimiter` fixed-window policy per client IP (after `UseForwardedHeaders`) protecting `/auth/hoyolab` and `/_blazor` connection/page requests.
  2. `HoyolabWebAuthSessionStore` (`TryIncrementSessionAttemptAsync` + `CheckAndConsumeUserAttemptAsync`) inside the Blazor component submit/OTP handlers, capping attempts per session and per `DiscordUserId`.
- **Rationale**: `MainApp` and `MatchTracker` share the server's outbound IP for HoYoLAB TCG polling. Bounding login traffic prevents abuse and protects existing polling workers from IP-level throttling.
- **Alternatives Considered**: Persisting a `DeviceId` column per `HoyolabAccount` in PostgreSQL. Deferred because `HoyolabAccount` already authenticates TCG APIs purely with `ltuid_v2`/`ltoken_v2` cookies, and avoiding a DB migration keeps deployment zero-downtime.

### 4. Backward-Compatible Discord Entry Point (`HoyolabWebAuthOptions.PublicBaseUrl`)
- **Decision**: Bind `HoyolabWebAuthOptions` (`PublicBaseUrl`, `SessionTtlMinutes = 5`, `MaxLoginAttemptsPerSession = 5`, `UserRateLimitMaxAttempts = 10`, `UserRateLimitWindowMinutes = 10`) in `MainApp`.
  - When `PublicBaseUrl` is a valid absolute URI: `/hoyolab add` and the `Add account` button on `/hoyolab list` send an ephemeral English message with `[ Login with Password (Web) ]` (custom button ID) and `[ Enter Token Manually ]` (opens the existing modal). Clicking `[ Login with Password (Web) ]` creates the Redis session and updates that ephemeral message with a clickable Discord `Link` button (`https://<PublicBaseUrl>/auth/hoyolab?session=...`) and expiry note.
  - When `PublicBaseUrl` is null/empty: both entry points fall back directly to opening the existing `ltuid_v2`/`ltoken_v2` modal, and `/auth/hoyolab` refuses linking requests, preserving 100% existing behavior for self-hosters without a public web domain.

### 5. Post-Web Discord Notification (`ModifyInteractionResponseAsync` with DM Fallback)
- **Decision**: After `HoyolabAccountService.AddHoyolabAccountAsync` saves the account, `HoyolabWebAuthCompletionService` builds the confirmation embed and `[ Enable Daily Snapshot ]` / `[ No, Maybe Later ]` buttons via `HoyolabAccountResponseHelper.CreateAccountAddedResponse` and:
  1. Attempts `RestClient.ModifyInteractionResponseAsync(session.ApplicationId, session.InteractionToken, ...)` to update the original ephemeral Discord message seamlessly (valid for 15 minutes).
  2. If `ModifyInteractionResponseAsync` fails (e.g., 15-minute token expired or `404`/`401` `RestException`), falls back to `RestClient.GetDMChannelAsync(session.DiscordUserId)` + `dmChannel.SendMessageAsync(...)`.
  3. If DM delivery also fails (user disabled server DMs), logs a warning and returns `DiscordNotified = false` to the Blazor UI so the user still sees that their account was linked and can run `/hoyolab list` or `/card-snapshot` in Discord.

### 6. Reverse Proxy Support & Phase 1 POC Removal
- **Decision**: Enable `app.UseForwardedHeaders()` (`ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto`) in `Program.cs` before routing/rate-limiting so public HTTPS reverse proxies preserve client IP and scheme, and remove `HoyolabAuthPocOptions` and `HoyolabAuthPocEndpoints` (`/poc/hoyolab-login`) as well as `HoyolabWebAuthEndpoints` (`/auth/hoyolab/api/*`).

## Risks / Trade-offs

- **[Fluent UI v5 `default-fuib.css` Viewport Lock on Mobile Browsers]** → Fluent UI v5's module script injects `default-fuib.css` (`body { height: 100dvh; overflow: hidden; }`), which blocks page scrolling on mobile Firefox/Android when forms expand or the virtual keyboard opens; mitigated by setting `no-fuib-style` on `<body>`, relying on `reboot.css`, adding `interactive-widget=resizes-content` + `overflow-x: clip`, and tightening mobile padding at `<= 480px`.
- **[Blazor Prerender-to-Circuit Flicker on Async Session Load]** → Re-instantiating `HoyolabLogin` on SignalR circuit connect with an async `LoadSessionAsync` call previously caused an intermediate render of `AuthStage.Credentials` while waiting on Redis; mitigated via `[PersistentState]` hand-off for `InitialLoadResult` and defaulting `_stage` to `AuthStage.Loading`.
- **[Blazor SignalR WebSocket over Reverse Proxy]** → Mobile users connect over SignalR (`/_blazor`); reverse proxies (Nginx, Cloudflare, Tailscale) must forward WebSocket `Upgrade` / `Connection` headers. Documented in deployment docs, with `[ Enter Token Manually ]` remaining available as fallback.
- **[Blazor DOM Reconciliation vs GeeTest `gt.js`]** → Mitigated by isolating GeeTest inside an empty `<div id="@_containerId">` managed solely by `hoyolab-geetest.js` via `IJSRuntime` and `DotNetObjectReference`, never re-rendering child nodes inside that div.
- **[HoYoLAB Anti-Bot / Shared IP Risk]** → Rate-limit per `DiscordUserId`, per session, and per IP, generate per-session `x-rpc-device_id`, and allow disabling web auth simply by leaving `HoyolabWebAuth:PublicBaseUrl` unset.
- **[Reverse Proxy Spoofing of `X-Forwarded-For`]** → Pair IP rate limiting with Discord-authenticated `DiscordUserId` rate limits in Redis (which cannot be spoofed by headers).
- **[Google / Apple / Social Accounts]** → Users without a HoYoverse password cannot use `webLoginByPassword`; mitigated by keeping `[ Enter Token Manually ]` side-by-side and noting this in the Discord prompt and Blazor page.
- **[Discord 15-Minute Interaction Token Expiry or Closed DMs]** → Mitigated by the `ModifyInteractionResponseAsync` -> DM fallback -> Blazor UI confirmation fallback chain, ensuring the linked account in PostgreSQL is never lost if notification delivery fails.

## Migration Plan

1. **No database migrations**: No EF Core schema changes are introduced.
2. **Packages**: Add `Microsoft.FluentUI.AspNetCore.Components` (`5.1.0`) and `Microsoft.FluentUI.AspNetCore.Components.Icons` (`5.1.0`) to `Directory.Packages.props` and `GitcgNetCord.MainApp.csproj`.
3. **Configuration**: Operators wishing to enable the web flow set `HoyolabWebAuth__PublicBaseUrl=https://your-domain.example` (or via OpenBao `HoyolabWebAuth:PublicBaseUrl`) behind an HTTPS reverse proxy that forwards WebSockets (`/_blazor`); existing deployments without this setting continue using the manual token modal unchanged.
4. **Rollback**: Clearing `HoyolabWebAuth:PublicBaseUrl` immediately reverts `/hoyolab add` and `Add account` to the manual modal without redeploying code or rolling back database state.
