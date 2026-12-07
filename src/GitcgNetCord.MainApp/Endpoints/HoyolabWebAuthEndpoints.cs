using System.Text.Json;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient;
using HoyolabHttpClient.Responses.WebLoginByPassword;
using Microsoft.Extensions.Options;

namespace GitcgNetCord.MainApp.Endpoints;

public static class HoyolabWebAuthEndpoints
{
    public const string PageRoute = "/auth/hoyolab";
    public const string LoginRoute = "/auth/hoyolab/api/login";
    public const string SendEmailOtpRoute = "/auth/hoyolab/api/send-email-otp";
    public const string VerifyEmailOtpRoute = "/auth/hoyolab/api/verify-email-otp";
    public const string SelectCharacterRoute = "/auth/hoyolab/api/select-character";
    public const string RateLimitPolicyName = "hoyolab-web-auth";

    public static IEndpointRouteBuilder MapHoyolabWebAuthEndpoints(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<HoyolabWebAuthOptions>>().Value;
        if (!options.TryGetPublicBaseUri(out _))
        {
            return app;
        }

        app.MapGet(PageRoute, HandleGetPageAsync)
            .RequireRateLimiting(RateLimitPolicyName)
            .ExcludeFromDescription();

        app.MapPost(LoginRoute, HandleLoginAsync)
            .RequireRateLimiting(RateLimitPolicyName)
            .ExcludeFromDescription();

        app.MapPost(SendEmailOtpRoute, HandleSendEmailOtpAsync)
            .RequireRateLimiting(RateLimitPolicyName)
            .ExcludeFromDescription();

        app.MapPost(VerifyEmailOtpRoute, HandleVerifyEmailOtpAsync)
            .RequireRateLimiting(RateLimitPolicyName)
            .ExcludeFromDescription();

        app.MapPost(SelectCharacterRoute, HandleSelectCharacterAsync)
            .RequireRateLimiting(RateLimitPolicyName)
            .ExcludeFromDescription();

        return app;
    }

    internal static async Task<IResult> HandleGetPageAsync(
        string? session,
        HoyolabWebAuthSessionStore sessionStore,
        HoyolabAccountService hoyolabAccountService,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        SetNoStoreHeaders(httpContext);

        var authSession = await sessionStore.GetSessionAsync(session, cancellationToken);
        if (authSession is null)
        {
            return Results.Content(ExpiredHtml, "text/html; charset=utf-8", statusCode: StatusCodes.Status410Gone);
        }

        IReadOnlyList<WebAuthSelectableCharacter>? pendingCharacters = null;
        if (authSession.State == HoyolabWebAuthSessionState.PendingCharacterSelection && authSession.GameRecords is not null)
        {
            var existing = await hoyolabAccountService.GetHoyolabAccountsAsync(authSession.DiscordUserId);
            var existingUids = existing.Select(x => x.GameRoleId).ToHashSet(StringComparer.Ordinal);
            pendingCharacters = authSession.GameRecords
                .Select(x => new WebAuthSelectableCharacter(
                    GameRoleId: x.GameRoleId,
                    Nickname: x.Nickname,
                    Level: x.Level,
                    Region: x.Region,
                    RegionName: x.RegionName,
                    IsAlreadyLinked: existingUids.Contains(x.GameRoleId)
                ))
                .ToList();
        }

        var bootstrap = new WebAuthPageBootstrap(
            SessionId: authSession.SessionId,
            State: authSession.State.ToString(),
            ExpiresAtUtc: authSession.ExpiresAtUtc,
            Characters: pendingCharacters
        );

        var bootstrapJson = JsonSerializer.Serialize(bootstrap, JsonOptions)
            .Replace("<", "\\u003c", StringComparison.Ordinal);

        var html = AuthHtmlTemplate.Replace("__BOOTSTRAP_JSON__", bootstrapJson, StringComparison.Ordinal);
        return Results.Content(html, "text/html; charset=utf-8");
    }

    internal static async Task<IResult> HandleLoginAsync(
        WebAuthLoginRequest request,
        HoyolabWebAuthSessionStore sessionStore,
        HoyolabHttpClientService hoyolab,
        HoyolabWebAuthCompletionService completionService,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        SetNoStoreHeaders(httpContext);

        if (string.IsNullOrWhiteSpace(request.SessionId)
            || string.IsNullOrWhiteSpace(request.Account)
            || string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.BadRequest(new WebAuthApiResponse(
                Status: "ValidationError",
                Message: "Session, HoYoLAB username/email, and password are required."
            ));
        }

        var (attemptAllowed, session) = await sessionStore.TryIncrementSessionAttemptAsync(
            request.SessionId.Trim(),
            cancellationToken
        );

        if (session is null)
        {
            return Results.Json(
                new WebAuthApiResponse(
                    Status: "SessionExpired",
                    Message: "This login link has expired or already been used. Please start again from Discord."
                ),
                statusCode: StatusCodes.Status404NotFound
            );
        }

        if (session.State != HoyolabWebAuthSessionState.PendingLogin)
        {
            return Results.Conflict(new WebAuthApiResponse(
                Status: "InvalidState",
                Message: "This session is already awaiting character selection."
            ));
        }

        if (!attemptAllowed)
        {
            return Results.Json(
                new WebAuthApiResponse(
                    Status: "RateLimited",
                    Message: "Too many login attempts for this link. Please generate a new link from Discord."
                ),
                statusCode: StatusCodes.Status429TooManyRequests
            );
        }

        var userRateLimit = await sessionStore.CheckAndConsumeUserAttemptAsync(session.DiscordUserId, cancellationToken);
        if (!userRateLimit.Allowed)
        {
            return Results.Json(
                new WebAuthApiResponse(
                    Status: "RateLimited",
                    Message: "You have made too many login attempts. Please wait a few minutes and try again."
                ),
                statusCode: StatusCodes.Status429TooManyRequests
            );
        }

        var logger = loggerFactory.CreateLogger("HoyolabWebAuth");

        var attempt = await hoyolab.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest(
                Account: request.Account.Trim(),
                Password: request.Password,
                DeviceId: session.DeviceId,
                AigisSolution: ToAigisSolution(request.AigisSolution),
                RiskVerifySolution: string.IsNullOrWhiteSpace(request.RiskTicket)
                    ? null
                    : new RiskVerifySolution(request.RiskTicket.Trim())
            ),
            cancellationToken
        );

        logger.LogInformation(
            "HoYoLAB web auth login attempt completed for DiscordUserId={DiscordUserId}, Status={Status}, HttpStatusCode={HttpStatusCode}, Retcode={Retcode}",
            session.DiscordUserId,
            attempt.Status,
            attempt.HttpStatusCode,
            attempt.Retcode
        );

        return await MapLoginAttemptToResponseAsync(session, attempt, completionService, cancellationToken);
    }

    internal static async Task<IResult> HandleSendEmailOtpAsync(
        WebAuthSendEmailOtpRequest request,
        HoyolabWebAuthSessionStore sessionStore,
        HoyolabHttpClientService hoyolab,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        SetNoStoreHeaders(httpContext);

        if (string.IsNullOrWhiteSpace(request.SessionId) || string.IsNullOrWhiteSpace(request.ActionTicket))
        {
            return Results.BadRequest(new WebAuthApiResponse(
                Status: "ValidationError",
                Message: "Session and verification ticket are required."
            ));
        }

        var session = await sessionStore.GetSessionAsync(request.SessionId.Trim(), cancellationToken);
        if (session is null)
        {
            return Results.Json(
                new WebAuthApiResponse(
                    Status: "SessionExpired",
                    Message: "This login link has expired or already been used. Please start again from Discord."
                ),
                statusCode: StatusCodes.Status404NotFound
            );
        }

        var userRateLimit = await sessionStore.CheckAndConsumeUserAttemptAsync(session.DiscordUserId, cancellationToken);
        if (!userRateLimit.Allowed)
        {
            return Results.Json(
                new WebAuthApiResponse(
                    Status: "RateLimited",
                    Message: "You have made too many verification requests. Please wait a few minutes and try again."
                ),
                statusCode: StatusCodes.Status429TooManyRequests
            );
        }

        var logger = loggerFactory.CreateLogger("HoyolabWebAuth");
        var ticket = request.ActionTicket.Trim();

        var info = await hoyolab.GetActionTicketInfoAsync(ticket, session.DeviceId, cancellationToken);
        var send = await hoyolab.CreateEmailCaptchaByActionTicketAsync(
            ticket,
            session.DeviceId,
            ToAigisSolution(request.AigisSolution),
            cancellationToken
        );

        logger.LogInformation(
            "HoYoLAB web auth send-email-otp completed for DiscordUserId={DiscordUserId}, Status={Status}, HttpStatusCode={HttpStatusCode}, Retcode={Retcode}",
            session.DiscordUserId,
            send.Status,
            send.HttpStatusCode,
            send.Retcode
        );

        if (send.Status == WebLoginAttemptStatus.Succeeded)
        {
            var hint = string.IsNullOrWhiteSpace(info.MaskedEmail) ? string.Empty : $" ({info.MaskedEmail})";
            return Results.Ok(new WebAuthApiResponse(
                Status: "OtpSent",
                Message: $"Verification code sent to your email{hint}. Please check your inbox or spam folder.",
                MaskedEmail: info.MaskedEmail
            ));
        }

        if (send.Status == WebLoginAttemptStatus.CaptchaRequired && send.Challenge is not null)
        {
            return Results.Ok(new WebAuthApiResponse(
                Status: "CaptchaRequired",
                Message: "Please complete the verification puzzle to send the email code.",
                MaskedEmail: info.MaskedEmail,
                Challenge: ToChallengeDto(send.Challenge)
            ));
        }

        return Results.Ok(new WebAuthApiResponse(
            Status: "Failed",
            Message: string.IsNullOrWhiteSpace(send.Message) ? "Failed to send email verification code." : send.Message,
            MaskedEmail: info.MaskedEmail
        ));
    }

    internal static async Task<IResult> HandleVerifyEmailOtpAsync(
        WebAuthVerifyEmailOtpRequest request,
        HoyolabWebAuthSessionStore sessionStore,
        HoyolabHttpClientService hoyolab,
        HoyolabWebAuthCompletionService completionService,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        SetNoStoreHeaders(httpContext);

        if (string.IsNullOrWhiteSpace(request.SessionId)
            || string.IsNullOrWhiteSpace(request.Account)
            || string.IsNullOrWhiteSpace(request.Password)
            || string.IsNullOrWhiteSpace(request.RiskTicket)
            || string.IsNullOrWhiteSpace(request.ActionTicket)
            || string.IsNullOrWhiteSpace(request.EmailCaptcha))
        {
            return Results.BadRequest(new WebAuthApiResponse(
                Status: "ValidationError",
                Message: "All verification fields and your email code are required."
            ));
        }

        var (attemptAllowed, session) = await sessionStore.TryIncrementSessionAttemptAsync(
            request.SessionId.Trim(),
            cancellationToken
        );

        if (session is null)
        {
            return Results.Json(
                new WebAuthApiResponse(
                    Status: "SessionExpired",
                    Message: "This login link has expired or already been used. Please start again from Discord."
                ),
                statusCode: StatusCodes.Status404NotFound
            );
        }

        if (!attemptAllowed)
        {
            return Results.Json(
                new WebAuthApiResponse(
                    Status: "RateLimited",
                    Message: "Too many verification attempts for this link. Please generate a new link from Discord."
                ),
                statusCode: StatusCodes.Status429TooManyRequests
            );
        }

        var userRateLimit = await sessionStore.CheckAndConsumeUserAttemptAsync(session.DiscordUserId, cancellationToken);
        if (!userRateLimit.Allowed)
        {
            return Results.Json(
                new WebAuthApiResponse(
                    Status: "RateLimited",
                    Message: "You have made too many verification attempts. Please wait a few minutes and try again."
                ),
                statusCode: StatusCodes.Status429TooManyRequests
            );
        }

        var logger = loggerFactory.CreateLogger("HoyolabWebAuth");

        var verify = await hoyolab.VerifyEmailOtpByActionTicketAsync(
            request.ActionTicket.Trim(),
            request.EmailCaptcha.Trim(),
            session.DeviceId,
            cancellationToken
        );

        logger.LogInformation(
            "HoYoLAB web auth verify-email-otp completed for DiscordUserId={DiscordUserId}, Status={Status}, HttpStatusCode={HttpStatusCode}, Retcode={Retcode}",
            session.DiscordUserId,
            verify.Status,
            verify.HttpStatusCode,
            verify.Retcode
        );

        if (verify.Status != WebLoginAttemptStatus.Succeeded)
        {
            return Results.Ok(new WebAuthApiResponse(
                Status: "Failed",
                Message: string.IsNullOrWhiteSpace(verify.Message) ? "Email verification code was rejected. Please check and try again." : verify.Message
            ));
        }

        var loginAttempt = await hoyolab.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest(
                Account: request.Account.Trim(),
                Password: request.Password,
                DeviceId: session.DeviceId,
                RiskVerifySolution: new RiskVerifySolution(request.RiskTicket.Trim())
            ),
            cancellationToken
        );

        logger.LogInformation(
            "HoYoLAB web auth post-OTP login completed for DiscordUserId={DiscordUserId}, Status={Status}, HttpStatusCode={HttpStatusCode}, Retcode={Retcode}",
            session.DiscordUserId,
            loginAttempt.Status,
            loginAttempt.HttpStatusCode,
            loginAttempt.Retcode
        );

        return await MapLoginAttemptToResponseAsync(session, loginAttempt, completionService, cancellationToken);
    }

    internal static async Task<IResult> HandleSelectCharacterAsync(
        WebAuthSelectCharacterRequest request,
        HoyolabWebAuthCompletionService completionService,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        SetNoStoreHeaders(httpContext);

        if (string.IsNullOrWhiteSpace(request.SessionId) || string.IsNullOrWhiteSpace(request.GameRoleId))
        {
            return Results.BadRequest(new WebAuthApiResponse(
                Status: "ValidationError",
                Message: "Session and character UID are required."
            ));
        }

        var completion = await completionService.CompleteCharacterSelectionAsync(
            request.SessionId.Trim(),
            request.GameRoleId.Trim(),
            cancellationToken
        );

        if (completion.Outcome == WebAuthCompletionOutcome.SessionInvalidOrExpired)
        {
            return Results.Json(
                new WebAuthApiResponse(Status: "SessionExpired", Message: completion.Message),
                statusCode: StatusCodes.Status404NotFound
            );
        }

        return Results.Ok(MapCompletionToResponse(completion));
    }

    private static async Task<IResult> MapLoginAttemptToResponseAsync(
        HoyolabWebAuthSession session,
        WebLoginAttemptResult attempt,
        HoyolabWebAuthCompletionService completionService,
        CancellationToken cancellationToken
    )
    {
        if (attempt.Status == WebLoginAttemptStatus.CaptchaRequired && attempt.Challenge is not null)
        {
            return Results.Ok(new WebAuthApiResponse(
                Status: "CaptchaRequired",
                Message: "Please complete the verification puzzle.",
                Challenge: ToChallengeDto(attempt.Challenge)
            ));
        }

        if (attempt.Status == WebLoginAttemptStatus.VerificationRequired && attempt.VerifyChallenge is not null)
        {
            return Results.Ok(new WebAuthApiResponse(
                Status: "VerificationRequired",
                Message: string.IsNullOrWhiteSpace(attempt.Message)
                    ? "New device verification is required. Sending a verification code to your email."
                    : attempt.Message,
                VerifyChallenge: new WebAuthVerifyChallengeDto(
                    RiskTicket: attempt.VerifyChallenge.RiskTicket,
                    ActionTicket: attempt.VerifyChallenge.ActionTicket,
                    VerifyType: attempt.VerifyChallenge.VerifyType
                )
            ));
        }

        if (attempt.Status == WebLoginAttemptStatus.Succeeded && attempt.Authorize is not null)
        {
            var completion = await completionService.CompleteAfterLoginAsync(session, attempt.Authorize, cancellationToken);
            return Results.Ok(MapCompletionToResponse(completion));
        }

        return Results.Ok(new WebAuthApiResponse(
            Status: "Failed",
            Message: MapSafeLoginErrorMessage(attempt)
        ));
    }

    private static WebAuthApiResponse MapCompletionToResponse(WebAuthCompletionResult completion) =>
        new(
            Status: completion.Outcome.ToString(),
            Message: completion.Message,
            DiscordNotified: completion.DiscordNotified,
            LinkedCharacter: completion.LinkedCharacter is null
                ? null
                : new WebAuthSelectableCharacter(
                    GameRoleId: completion.LinkedCharacter.GameRoleId,
                    Nickname: completion.LinkedCharacter.Nickname,
                    Level: completion.LinkedCharacter.Level,
                    Region: completion.LinkedCharacter.Region,
                    RegionName: completion.LinkedCharacter.RegionName,
                    IsAlreadyLinked: false
                ),
            Characters: completion.SelectableCharacters
        );

    private static string MapSafeLoginErrorMessage(WebLoginAttemptResult attempt)
    {
        if (!string.IsNullOrWhiteSpace(attempt.Message) && !attempt.Message.Equals("NA", StringComparison.OrdinalIgnoreCase))
        {
            return attempt.Message;
        }

        return attempt.Retcode switch
        {
            -3002 or -3004 => "Incorrect HoYoLAB username/email or password.",
            -3006 => "Too many login attempts. Please wait and try again later.",
            _ => "HoYoLAB login failed. Please verify your credentials or try Enter Token Manually in Discord."
        };
    }

    private static AigisSolution? ToAigisSolution(WebAuthAigisSolutionDto? dto) =>
        dto is null
            ? null
            : new AigisSolution(
                SessionId: dto.SessionId,
                GeetestChallenge: dto.GeetestChallenge,
                GeetestValidate: dto.GeetestValidate,
                GeetestSeccode: dto.GeetestSeccode
            );

    private static WebAuthAigisChallengeDto? ToChallengeDto(AigisChallengeResult? challenge) =>
        challenge is null
            ? null
            : new WebAuthAigisChallengeDto(
                SessionId: challenge.SessionId,
                MmtType: challenge.MmtType,
                Gt: challenge.GeetestV3?.Gt,
                Challenge: challenge.GeetestV3?.Challenge,
                NewCaptcha: challenge.GeetestV3?.NewCaptcha ?? 1,
                Success: challenge.GeetestV3?.Success ?? 1
            );

    private static void SetNoStoreHeaders(HttpContext httpContext)
    {
        httpContext.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        httpContext.Response.Headers.Pragma = "no-cache";
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public sealed record WebAuthPageBootstrap(
        string SessionId,
        string State,
        DateTimeOffset ExpiresAtUtc,
        IReadOnlyList<WebAuthSelectableCharacter>? Characters
    );

    public sealed record WebAuthAigisSolutionDto(
        string SessionId,
        string GeetestChallenge,
        string GeetestValidate,
        string GeetestSeccode
    );

    public sealed record WebAuthLoginRequest(
        string SessionId,
        string Account,
        string Password,
        WebAuthAigisSolutionDto? AigisSolution = null,
        string? RiskTicket = null
    );

    public sealed record WebAuthSendEmailOtpRequest(
        string SessionId,
        string ActionTicket,
        WebAuthAigisSolutionDto? AigisSolution = null
    );

    public sealed record WebAuthVerifyEmailOtpRequest(
        string SessionId,
        string Account,
        string Password,
        string RiskTicket,
        string ActionTicket,
        string EmailCaptcha
    );

    public sealed record WebAuthSelectCharacterRequest(
        string SessionId,
        string GameRoleId
    );

    public sealed record WebAuthAigisChallengeDto(
        string SessionId,
        int MmtType,
        string? Gt,
        string? Challenge,
        int NewCaptcha,
        int Success
    );

    public sealed record WebAuthVerifyChallengeDto(
        string RiskTicket,
        string ActionTicket,
        string VerifyType
    );

    public sealed record WebAuthApiResponse(
        string Status,
        string Message,
        WebAuthAigisChallengeDto? Challenge = null,
        WebAuthVerifyChallengeDto? VerifyChallenge = null,
        string? MaskedEmail = null,
        bool? DiscordNotified = null,
        WebAuthSelectableCharacter? LinkedCharacter = null,
        IReadOnlyList<WebAuthSelectableCharacter>? Characters = null
    );

    private const string ExpiredHtml = """
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>HoYoLAB Link Expired</title>
  <style>
    :root { color-scheme: dark; }
    body { margin: 0; padding: 28px 16px; font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif; background: #0f1117; color: #eef1f7; }
    .card { max-width: 480px; margin: 0 auto; background: #181c26; border: 1px solid #8e2c3a; border-radius: 12px; padding: 20px; }
    h1 { font-size: 1.2rem; margin: 0 0 8px; }
    p { margin: 0; color: #c4ccdc; line-height: 1.5; }
  </style>
</head>
<body>
  <div class="card">
    <h1>Login Link Expired or Invalid</h1>
    <p>This single-use HoYoLAB link has expired or has already been used. Please return to Discord and run <strong>/hoyolab add</strong> to request a new link.</p>
  </div>
</body>
</html>
""";

    private const string AuthHtmlTemplate = """
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>Link HoYoLAB Account</title>
  <style>
    :root {
      color-scheme: dark;
      --bg: #0f1117;
      --card: #181c26;
      --border: #2a3142;
      --text: #eef1f7;
      --muted: #9aa4b8;
      --accent: #6c8cff;
      --accent-hover: #839eff;
      --warn-bg: #2b2212;
      --warn-border: #8a641b;
      --ok-bg: #11261b;
      --ok-border: #2b7a4b;
      --err-bg: #2b1418;
      --err-border: #8e2c3a;
    }
    * { box-sizing: border-box; }
    body {
      margin: 0;
      padding: 20px 14px 48px;
      font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif;
      background: var(--bg);
      color: var(--text);
      line-height: 1.5;
    }
    .container { max-width: 480px; margin: 0 auto; }
    .card {
      background: var(--card);
      border: 1px solid var(--border);
      border-radius: 12px;
      padding: 20px;
      margin-bottom: 16px;
    }
    h1 { font-size: 1.25rem; margin: 0 0 6px; }
    .subtitle { color: var(--muted); font-size: 0.9rem; margin: 0 0 14px; }
    .banner {
      border-radius: 8px;
      padding: 10px 12px;
      font-size: 0.85rem;
      margin-bottom: 14px;
      background: var(--warn-bg);
      border: 1px solid var(--warn-border);
    }
    .banner.ok { background: var(--ok-bg); border-color: var(--ok-border); }
    .banner.err { background: var(--err-bg); border-color: var(--err-border); }
    label { display: block; font-size: 0.85rem; color: var(--muted); margin: 10px 0 5px; }
    input[type="text"], input[type="password"] {
      width: 100%;
      padding: 11px 12px;
      border-radius: 8px;
      border: 1px solid var(--border);
      background: #10131a;
      color: var(--text);
      font-size: 1rem;
    }
    .row { display: flex; gap: 8px; align-items: center; }
    button {
      margin-top: 14px;
      width: 100%;
      padding: 12px 14px;
      border-radius: 8px;
      border: none;
      background: var(--accent);
      color: #fff;
      font-size: 1rem;
      font-weight: 600;
      cursor: pointer;
    }
    button:hover:not(:disabled) { background: var(--accent-hover); }
    button:disabled { opacity: 0.55; cursor: not-allowed; }
    button.secondary {
      width: auto;
      margin-top: 0;
      padding: 10px 12px;
      font-size: 0.85rem;
      background: #262c3d;
      white-space: nowrap;
    }
    .char-option {
      display: flex;
      gap: 10px;
      align-items: flex-start;
      padding: 10px 12px;
      border: 1px solid var(--border);
      border-radius: 8px;
      background: #10131a;
      margin-top: 8px;
      cursor: pointer;
    }
    .char-option input { margin-top: 4px; }
    .char-title { font-weight: 600; display: block; }
    .char-meta { font-size: 0.82rem; color: var(--muted); display: block; }
    #captcha-box { margin-top: 10px; min-height: 44px; }
    .hidden { display: none; }
  </style>
</head>
<body>
  <div class="container">
    <div class="card">
      <h1>Link HoYoLAB Account</h1>
      <p class="subtitle">Sign in with your HoYoLAB username/email and password to link your Genshin Impact account to Discord.</p>

      <div class="banner">
        <strong>Privacy Notice:</strong> Your password is used transiently in memory only to obtain your HoYoLAB session token and is never saved or sent to Discord. If you log in via Google, Apple, or social accounts, close this page and choose <strong>Enter Token Manually</strong> in Discord.
      </div>

      <div id="status-banner" class="banner hidden"></div>

      <form id="login-form">
        <label for="account">HoYoLAB Username or Email</label>
        <input id="account" name="account" type="text" autocomplete="username" required />

        <label for="password">Password</label>
        <input id="password" name="password" type="password" autocomplete="current-password" required />

        <button type="submit" id="submit-btn">Sign In</button>
      </form>

      <div id="captcha-section" class="hidden">
        <label>Verification Required — tap below and solve the puzzle:</label>
        <div id="captcha-box"></div>
      </div>

      <div id="otp-section" class="hidden">
        <label for="otp-code">New Device Verification — Enter Email Code</label>
        <p id="otp-status" class="subtitle"></p>
        <div class="row">
          <input id="otp-code" type="text" inputmode="numeric" autocomplete="one-time-code" placeholder="6-digit code from email" />
          <button type="button" id="resend-otp-btn" class="secondary">Resend</button>
        </div>
        <button type="button" id="verify-otp-btn">Verify Code &amp; Sign In</button>
      </div>

      <div id="character-section" class="hidden">
        <label>Select a Genshin Impact Character to Link:</label>
        <div id="character-list"></div>
        <button type="button" id="confirm-character-btn">Link Selected Character</button>
      </div>

      <div id="done-section" class="hidden">
        <p id="done-summary"></p>
      </div>
    </div>
  </div>

  <script id="session-bootstrap" type="application/json">__BOOTSTRAP_JSON__</script>
  <script src="https://static.geetest.com/static/tools/gt.js"></script>
  <script>
    (function () {
      const bootstrap = JSON.parse(document.getElementById("session-bootstrap").textContent);
      const form = document.getElementById("login-form");
      const accountInput = document.getElementById("account");
      const passwordInput = document.getElementById("password");
      const submitBtn = document.getElementById("submit-btn");
      const statusBanner = document.getElementById("status-banner");
      const captchaSection = document.getElementById("captcha-section");
      const captchaBox = document.getElementById("captcha-box");
      const otpSection = document.getElementById("otp-section");
      const otpStatus = document.getElementById("otp-status");
      const otpCodeInput = document.getElementById("otp-code");
      const resendOtpBtn = document.getElementById("resend-otp-btn");
      const verifyOtpBtn = document.getElementById("verify-otp-btn");
      const characterSection = document.getElementById("character-section");
      const characterList = document.getElementById("character-list");
      const confirmCharacterBtn = document.getElementById("confirm-character-btn");
      const doneSection = document.getElementById("done-section");
      const doneSummary = document.getElementById("done-summary");

      let activeVerifyChallenge = null;

      function setBanner(text, kind) {
        statusBanner.classList.remove("hidden");
        statusBanner.className = "banner" + (kind ? " " + kind : "");
        statusBanner.textContent = text;
      }

      function renderCharacters(characters) {
        form.classList.add("hidden");
        captchaSection.classList.add("hidden");
        otpSection.classList.add("hidden");
        characterSection.classList.remove("hidden");
        characterList.innerHTML = "";

        characters.forEach(function (ch, idx) {
          const label = document.createElement("label");
          label.className = "char-option";

          const radio = document.createElement("input");
          radio.type = "radio";
          radio.name = "gameRoleId";
          radio.value = ch.gameRoleId;
          if (idx === 0) radio.checked = true;

          const textWrap = document.createElement("div");
          const title = document.createElement("span");
          title.className = "char-title";
          title.textContent = ch.nickname + (ch.isAlreadyLinked ? " [Already Linked - Select to update token]" : "");

          const meta = document.createElement("span");
          meta.className = "char-meta";
          meta.textContent = "Lv. " + ch.level + " " + ch.regionName + " (" + ch.gameRoleId + ")";

          textWrap.appendChild(title);
          textWrap.appendChild(meta);
          label.appendChild(radio);
          label.appendChild(textWrap);
          characterList.appendChild(label);
        });
      }

      function renderDone(data) {
        form.classList.add("hidden");
        captchaSection.classList.add("hidden");
        otpSection.classList.add("hidden");
        characterSection.classList.add("hidden");
        doneSection.classList.remove("hidden");
        passwordInput.value = "";

        setBanner(data.message, "ok");
        if (data.linkedCharacter) {
          const ch = data.linkedCharacter;
          doneSummary.textContent =
            "Linked " + ch.nickname + " (UID: " + ch.gameRoleId + ", " + ch.regionName + "). You may now close this page and return to Discord.";
        } else {
          doneSummary.textContent = "You may now close this page and return to Discord.";
        }
      }

      function renderGeetest(challenge, onSolved) {
        captchaSection.classList.remove("hidden");
        captchaBox.innerHTML = "";

        if (typeof window.initGeetest !== "function") {
          setBanner("Failed to load GeeTest verification script. Please disable any script blocker or use Enter Token Manually in Discord.", "err");
          return;
        }

        if (challenge.mmtType !== 1 || !challenge.gt || !challenge.challenge) {
          setBanner("Unsupported verification challenge from HoYoLAB. Please use Enter Token Manually in Discord.", "err");
          return;
        }

        window.initGeetest({
          gt: challenge.gt,
          challenge: challenge.challenge,
          api_server: "api-na.geetest.com",
          lang: "en",
          offline: challenge.success !== 1,
          new_captcha: challenge.newCaptcha === 1,
          product: "popup",
          width: "100%"
        }, function (captchaObj) {
          captchaObj.appendTo(captchaBox);

          captchaObj.onSuccess(function () {
            const result = captchaObj.getValidate();
            if (!result) {
              setBanner("Verification completed without tokens. Please retry.", "err");
              return;
            }
            onSolved({
              sessionId: challenge.sessionId,
              geetestChallenge: result.geetest_challenge,
              geetestValidate: result.geetest_validate,
              geetestSeccode: result.geetest_seccode
            });
          });

          captchaObj.onError(function () {
            setBanner("Verification widget encountered a network error. Please try again.", "err");
          });

          captchaObj.onClose(function () {
            setBanner("Verification closed before completion. Tap the verification button to try again.", "");
          });
        });
      }

      async function handleAuthResponse(data, currentRiskTicket) {
        if (data.status === "Linked") {
          renderDone(data);
        } else if (data.status === "CharacterSelectionRequired" && Array.isArray(data.characters)) {
          setBanner(data.message, "");
          renderCharacters(data.characters);
        } else if (data.status === "CaptchaRequired" && data.challenge) {
          setBanner(data.message, "");
          renderGeetest(data.challenge, function (sol) {
            submitLogin(sol, currentRiskTicket);
          });
        } else if (data.status === "VerificationRequired" && data.verifyChallenge) {
          captchaSection.classList.add("hidden");
          activeVerifyChallenge = data.verifyChallenge;
          otpSection.classList.remove("hidden");
          otpCodeInput.value = "";
          setBanner(data.message, "");
          await sendEmailOtp(null);
        } else if (data.status === "SessionExpired") {
          form.classList.add("hidden");
          captchaSection.classList.add("hidden");
          otpSection.classList.add("hidden");
          characterSection.classList.add("hidden");
          setBanner(data.message, "err");
        } else {
          captchaSection.classList.add("hidden");
          setBanner(data.message || "Authentication failed.", "err");
        }
      }

      async function sendEmailOtp(aigisSolution) {
        if (!activeVerifyChallenge) return;

        resendOtpBtn.disabled = true;
        otpStatus.textContent = "Requesting verification email from HoYoLAB...";

        try {
          const response = await fetch("/auth/hoyolab/api/send-email-otp", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
              sessionId: bootstrap.sessionId,
              actionTicket: activeVerifyChallenge.actionTicket,
              aigisSolution: aigisSolution
            })
          });

          const data = await response.json();
          if (data.status === "OtpSent") {
            captchaSection.classList.add("hidden");
            otpStatus.textContent = data.message;
            setBanner(data.message, "");
          } else if (data.status === "CaptchaRequired" && data.challenge) {
            otpStatus.textContent = data.message;
            setBanner(data.message, "");
            renderGeetest(data.challenge, function (sol) {
              sendEmailOtp(sol);
            });
          } else {
            otpStatus.textContent = data.message || "Could not send email code.";
            setBanner(data.message || "Failed to send email verification code.", "err");
          }
        } catch (err) {
          setBanner("Network error while requesting verification email.", "err");
        } finally {
          resendOtpBtn.disabled = false;
        }
      }

      async function verifyEmailOtp() {
        if (!activeVerifyChallenge) return;
        const code = otpCodeInput.value.trim();
        if (!code) {
          setBanner("Please enter the verification code from your email.", "err");
          return;
        }

        verifyOtpBtn.disabled = true;
        try {
          const response = await fetch("/auth/hoyolab/api/verify-email-otp", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
              sessionId: bootstrap.sessionId,
              account: accountInput.value,
              password: passwordInput.value,
              riskTicket: activeVerifyChallenge.riskTicket,
              actionTicket: activeVerifyChallenge.actionTicket,
              emailCaptcha: code
            })
          });
          const data = await response.json();
          await handleAuthResponse(data, activeVerifyChallenge.riskTicket);
        } catch (err) {
          setBanner("Network error while verifying email code.", "err");
        } finally {
          verifyOtpBtn.disabled = false;
        }
      }

      async function submitLogin(aigisSolution, riskTicket) {
        submitBtn.disabled = true;
        if (!aigisSolution && !riskTicket) {
          captchaSection.classList.add("hidden");
          captchaBox.innerHTML = "";
          otpSection.classList.add("hidden");
          activeVerifyChallenge = null;
        }

        try {
          const response = await fetch("/auth/hoyolab/api/login", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
              sessionId: bootstrap.sessionId,
              account: accountInput.value,
              password: passwordInput.value,
              aigisSolution: aigisSolution,
              riskTicket: riskTicket || null
            })
          });
          const data = await response.json();
          await handleAuthResponse(data, riskTicket);
        } catch (err) {
          setBanner("Network error while signing in.", "err");
        } finally {
          submitBtn.disabled = false;
        }
      }

      async function submitSelectedCharacter() {
        const selected = characterList.querySelector('input[name="gameRoleId"]:checked');
        if (!selected) {
          setBanner("Please select a character.", "err");
          return;
        }

        confirmCharacterBtn.disabled = true;
        try {
          const response = await fetch("/auth/hoyolab/api/select-character", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
              sessionId: bootstrap.sessionId,
              gameRoleId: selected.value
            })
          });
          const data = await response.json();
          await handleAuthResponse(data, null);
        } catch (err) {
          setBanner("Network error while linking selected character.", "err");
        } finally {
          confirmCharacterBtn.disabled = false;
        }
      }

      form.addEventListener("submit", function (e) {
        e.preventDefault();
        submitLogin(null, null);
      });
      resendOtpBtn.addEventListener("click", function () {
        sendEmailOtp(null);
      });
      verifyOtpBtn.addEventListener("click", function () {
        verifyEmailOtp();
      });
      confirmCharacterBtn.addEventListener("click", function () {
        submitSelectedCharacter();
      });

      if (bootstrap.state === "PendingCharacterSelection" && Array.isArray(bootstrap.characters)) {
        renderCharacters(bootstrap.characters);
        setBanner("Select the Genshin Impact character you want to link.", "");
      }
    })();
  </script>
</body>
</html>
""";
}
