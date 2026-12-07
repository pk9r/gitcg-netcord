# Tasks

## 1. Configuration, Reverse Proxy Wiring, and Passport Client Hardening

- [x] 1.1 Add `HoyolabWebAuthOptions` (`PublicBaseUrl`, `SessionTtlMinutes = 5`, `MaxLoginAttemptsPerSession = 5`, `UserRateLimitMaxAttempts = 10`, `UserRateLimitWindowMinutes = 10`) with configuration binding and data-annotation validation in `GitcgNetCord.MainApp`, and verify configuration binding & URL validation with xUnit tests.
- [x] 1.2 Configure `UseForwardedHeaders` (`XForwardedFor | XForwardedProto`) and ASP.NET Core `AddRateLimiter` policy for web auth endpoints in `src/GitcgNetCord.MainApp/Program.cs`, and verify `Program` startup and middleware registration build cleanly.
- [x] 1.3 Review and harden `HoyolabHttpClientService` passport/verifier responses and error mapping (explicitly stripping raw tokens/cookies from any diagnostic/error fields when not needed and handling `getActionTicketInfo` masked email extraction if returned), and verify existing and new `HoyolabHttpClient` xUnit tests pass.

## 2. Redis Web Auth Session Store and Account Completion Service

- [x] 2.1 Implement `HoyolabWebAuthSessionStore` backed by `IDistributedCache` (Redis) supporting cryptographically random single-use session tokens, TTL expiration, per-session login attempt counters, `PendingCharacterSelection` state (caching only `HoyolabAuthorize` + `GameRecord` list, never passwords), and per-`DiscordUserId` sliding/fixed rate limiting; verify all state transitions, single-use consumption, and rate limits with xUnit unit tests.
- [x] 2.2 Implement `HoyolabWebAuthCompletionService` to filter Genshin Impact records (`GameId == 2`), persist single or selected characters via `HoyolabAccountService.AddHoyolabAccountAsync` (handling unique constraint/duplicate updates), consume the Redis session, and notify Discord via `RestClient.ModifyInteractionResponseAsync` with fallback to `RestClient.GetDMChannelAsync` + `SendMessageAsync` carrying `HoyolabAccountResponseHelper.CreateAccountAddedResponse`; verify single-character, multi-character, and DM fallback paths with xUnit tests.

## 3. NetCord Command and Component Interaction Integration

- [x] 3.1 Update `/hoyolab add` (`HoyolabAccountsSlashCommand.AddAsync`) and `Add account` (`AddHoyolabAccountComponentInteraction.ExecuteAsync`) to check `HoyolabWebAuthOptions.PublicBaseUrl`: when configured, send an ephemeral English choice message with `[ Login with Password (Web) ]` and `[ Enter Token Manually ]` buttons (noting Google/Apple logins require manual tokens); when unconfigured, fall back to opening the existing `ltuid_v2`/`ltoken_v2` modal directly. Verify both configured and unconfigured behaviors with xUnit tests.
- [x] 3.2 Add the NetCord button handler for `[ Login with Password (Web) ]` in `HoyolabAccountModule` to enforce per-user rate limits, create the Redis session storing `ApplicationId` and `InteractionToken`, and update the ephemeral message with a clickable Discord `Link` button (`<PublicBaseUrl>/auth/hoyolab?session=...`) and expiration notice; add the `[ Enter Token Manually ]` handler to open the existing modal, and verify both with xUnit tests.

## 4. Production Web Auth Endpoints, Mobile UI, and POC Cleanup

- [x] 4.1 Implement `HoyolabWebAuthEndpoints` (`GET /auth/hoyolab`, `POST /auth/hoyolab/api/login`, `POST /auth/hoyolab/api/send-email-otp`, `POST /auth/hoyolab/api/verify-email-otp`, `POST /auth/hoyolab/api/select-character`) with `Cache-Control: no-store`, rate limiting, zero-secret logging, GeeTest v3 (`api_server: "api-na.geetest.com"`), Email OTP (`-3239` / `X-Rpc-Verify`), and web character selector UI (marking `[Already Linked - Select to update token]`), and verify endpoint handlers with xUnit tests.
- [x] 4.2 Remove Phase 1 temporary POC files (`HoyolabAuthPocOptions`, `HoyolabAuthPocEndpoints` at `/poc/hoyolab-login`) and migrate/replace `HoyolabAuthPocTests` with comprehensive production `HoyolabWebAuthTests`, confirming `/poc/hoyolab-login` is no longer mapped.

## 5. End-to-End Verification and Documentation

- [x] 5.1 Run xUnit tests via `dotnet test tests/GitcgNetCord.MainApp.Tests/GitcgNetCord.MainApp.Tests.csproj` and full solution Release verification (`dotnet build GitcgNetCord.slnx --configuration Release` and `dotnet test GitcgNetCord.slnx --configuration Release --no-build`), confirming 0 warnings/failures (stopping/restarting Aspire `main` and `match-tracker` resources around builds if active).
- [x] 5.2 Update `docs/wiki/HoYoLAB-Account-Management.md`, `docs/wiki/HoYoLAB-Account-Management-vi.md`, and `docs/wiki/Self-Hosting-and-Deployment.md` to document `Login with Password (Web)`, Google/Apple fallback guidance, and `HoyolabWebAuth__PublicBaseUrl` configuration; verify wiki links and formatting.
