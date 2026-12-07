using GitcgNetCord.MainApp.Configuration;
using HoyolabHttpClient;
using HoyolabHttpClient.Responses.WebLoginByPassword;
using Microsoft.Extensions.Options;

namespace GitcgNetCord.MainApp.Endpoints;

public static class HoyolabAuthPocEndpoints
{
    public const string PageRoute = "/poc/hoyolab-login";
    public const string AttemptRoute = "/poc/hoyolab-login/attempt";
    public const string SendEmailOtpRoute = "/poc/hoyolab-login/send-email-otp";
    public const string VerifyEmailOtpRoute = "/poc/hoyolab-login/verify-email-otp";

    public static bool IsPocEnabled(IHostEnvironment environment, HoyolabAuthPocOptions options)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);

        return options.Enabled ?? environment.IsDevelopment();
    }

    public static IEndpointRouteBuilder MapHoyolabAuthPocEndpoints(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<HoyolabAuthPocOptions>>().Value;
        if (!IsPocEnabled(app.Environment, options))
        {
            return app;
        }

        app.MapGet(PageRoute, (HttpContext httpContext) =>
        {
            httpContext.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            return Results.Content(PocHtml, "text/html; charset=utf-8");
        })
        .ExcludeFromDescription();

        app.MapPost(AttemptRoute, HandleLoginAttemptAsync)
            .ExcludeFromDescription();

        app.MapPost(SendEmailOtpRoute, HandleSendEmailOtpAsync)
            .ExcludeFromDescription();

        app.MapPost(VerifyEmailOtpRoute, HandleVerifyEmailOtpAsync)
            .ExcludeFromDescription();

        return app;
    }

    internal static async Task<IResult> HandleLoginAttemptAsync(
        PocLoginAttemptRequest request,
        HoyolabHttpClientService hoyolab,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        httpContext.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";

        if (string.IsNullOrWhiteSpace(request.Account) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.BadRequest(new PocLoginAttemptResponse(
                Status: "ValidationError",
                HttpStatusCode: StatusCodes.Status400BadRequest,
                Retcode: null,
                Message: "Account and password are required.",
                Challenge: null,
                VerifyChallenge: null,
                SuccessResult: null,
                DiagnosticHeaders: new Dictionary<string, string>(),
                RawResponseBody: null
            ));
        }

        var logger = loggerFactory.CreateLogger("HoyolabAuthPoc");

        var attempt = await hoyolab.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest(
                Account: request.Account.Trim(),
                Password: request.Password,
                DeviceId: request.DeviceId,
                AigisSolution: ToAigisSolution(request.AigisSolution),
                RiskVerifySolution: string.IsNullOrWhiteSpace(request.RiskTicket)
                    ? null
                    : new RiskVerifySolution(request.RiskTicket.Trim())
            ),
            cancellationToken
        );

        logger.LogInformation(
            "HoYoLAB auth POC attempt completed with Status={Status}, HttpStatusCode={HttpStatusCode}, Retcode={Retcode}",
            attempt.Status,
            attempt.HttpStatusCode,
            attempt.Retcode
        );

        return await BuildLoginAttemptHttpResultAsync(attempt, hoyolab, cancellationToken);
    }

    internal static async Task<IResult> HandleSendEmailOtpAsync(
        PocSendEmailOtpRequest request,
        HoyolabHttpClientService hoyolab,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        httpContext.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";

        if (string.IsNullOrWhiteSpace(request.ActionTicket))
        {
            return Results.BadRequest(new PocVerifierActionResponse(
                Status: "ValidationError",
                HttpStatusCode: StatusCodes.Status400BadRequest,
                Retcode: null,
                Message: "actionTicket is required.",
                Challenge: null,
                TicketInfoRawBody: null,
                DiagnosticHeaders: new Dictionary<string, string>(),
                RawResponseBody: null
            ));
        }

        var logger = loggerFactory.CreateLogger("HoyolabAuthPoc");
        var actionTicket = request.ActionTicket.Trim();

        var ticketInfo = await hoyolab.GetActionTicketInfoAsync(
            actionTicket,
            request.DeviceId,
            cancellationToken
        );

        var sendResult = await hoyolab.CreateEmailCaptchaByActionTicketAsync(
            actionTicket,
            request.DeviceId,
            ToAigisSolution(request.AigisSolution),
            cancellationToken
        );

        logger.LogInformation(
            "HoYoLAB auth POC send-email-otp completed with Status={Status}, HttpStatusCode={HttpStatusCode}, Retcode={Retcode}",
            sendResult.Status,
            sendResult.HttpStatusCode,
            sendResult.Retcode
        );

        return Results.Ok(new PocVerifierActionResponse(
            Status: sendResult.Status.ToString(),
            HttpStatusCode: sendResult.HttpStatusCode,
            Retcode: sendResult.Retcode,
            Message: sendResult.Message,
            Challenge: ToChallengeDto(sendResult.Challenge),
            TicketInfoRawBody: ticketInfo.RawResponseBody,
            DiagnosticHeaders: sendResult.DiagnosticHeaders,
            RawResponseBody: sendResult.RawResponseBody
        ));
    }

    internal static async Task<IResult> HandleVerifyEmailOtpAsync(
        PocVerifyEmailOtpRequest request,
        HoyolabHttpClientService hoyolab,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        httpContext.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";

        if (string.IsNullOrWhiteSpace(request.ActionTicket)
            || string.IsNullOrWhiteSpace(request.RiskTicket)
            || string.IsNullOrWhiteSpace(request.EmailCaptcha)
            || string.IsNullOrWhiteSpace(request.Account)
            || string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.BadRequest(new PocLoginAttemptResponse(
                Status: "ValidationError",
                HttpStatusCode: StatusCodes.Status400BadRequest,
                Retcode: null,
                Message: "Account, password, riskTicket, actionTicket, and emailCaptcha are required.",
                Challenge: null,
                VerifyChallenge: null,
                SuccessResult: null,
                DiagnosticHeaders: new Dictionary<string, string>(),
                RawResponseBody: null
            ));
        }

        var logger = loggerFactory.CreateLogger("HoyolabAuthPoc");

        var verifyResult = await hoyolab.VerifyEmailOtpByActionTicketAsync(
            request.ActionTicket.Trim(),
            request.EmailCaptcha.Trim(),
            request.DeviceId,
            cancellationToken
        );

        logger.LogInformation(
            "HoYoLAB auth POC verify-email-otp completed with Status={Status}, HttpStatusCode={HttpStatusCode}, Retcode={Retcode}",
            verifyResult.Status,
            verifyResult.HttpStatusCode,
            verifyResult.Retcode
        );

        if (verifyResult.Status != WebLoginAttemptStatus.Succeeded)
        {
            return Results.Ok(new PocLoginAttemptResponse(
                Status: verifyResult.Status.ToString(),
                HttpStatusCode: verifyResult.HttpStatusCode,
                Retcode: verifyResult.Retcode,
                Message: verifyResult.Message,
                Challenge: ToChallengeDto(verifyResult.Challenge),
                VerifyChallenge: null,
                SuccessResult: null,
                DiagnosticHeaders: verifyResult.DiagnosticHeaders,
                RawResponseBody: verifyResult.RawResponseBody
            ));
        }

        var loginAttempt = await hoyolab.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest(
                Account: request.Account.Trim(),
                Password: request.Password,
                DeviceId: request.DeviceId,
                RiskVerifySolution: new RiskVerifySolution(request.RiskTicket.Trim())
            ),
            cancellationToken
        );

        logger.LogInformation(
            "HoYoLAB auth POC post-OTP login completed with Status={Status}, HttpStatusCode={HttpStatusCode}, Retcode={Retcode}",
            loginAttempt.Status,
            loginAttempt.HttpStatusCode,
            loginAttempt.Retcode
        );

        return await BuildLoginAttemptHttpResultAsync(loginAttempt, hoyolab, cancellationToken);
    }

    private static async Task<IResult> BuildLoginAttemptHttpResultAsync(
        WebLoginAttemptResult attempt,
        HoyolabHttpClientService hoyolab,
        CancellationToken cancellationToken
    )
    {
        PocSuccessDetails? successDetails = null;
        if (attempt.Status == WebLoginAttemptStatus.Succeeded && attempt.Authorize is not null)
        {
            var gameRecordVerified = false;
            string? gameRecordError = null;
            var genshinCharacters = new List<PocGenshinCharacter>();

            try
            {
                var card = await hoyolab.GetGameRecordCardAsync(attempt.Authorize, cancellationToken);
                gameRecordVerified = true;
                genshinCharacters = card.List
                    .Where(x => x.GameId == 2)
                    .Select(x => new PocGenshinCharacter(
                        GameRoleId: x.GameRoleId,
                        Nickname: x.Nickname,
                        Level: x.Level,
                        Region: x.Region,
                        RegionName: x.RegionName
                    ))
                    .ToList();
            }
            catch (Exception ex)
            {
                gameRecordError = ex.Message;
            }

            var cookies = attempt.Cookies ?? new Dictionary<string, string>();
            var cookieHeader = string.Join("; ", cookies.Select(kv => $"{kv.Key}={kv.Value}"));

            successDetails = new PocSuccessDetails(
                HoyolabUserId: attempt.Authorize.HoyolabUserId,
                MaskedToken: MaskSecret(attempt.Authorize.Token),
                FullToken: attempt.Authorize.Token,
                CookieHeader: cookieHeader,
                Cookies: cookies,
                AccountId: attempt.Data?.UserInfo.AccountId,
                GameRecordVerified: gameRecordVerified,
                GameRecordError: gameRecordError,
                GenshinCharacters: genshinCharacters
            );
        }

        PocVerifyChallenge? verifyDto = attempt.VerifyChallenge is null
            ? null
            : new PocVerifyChallenge(
                RiskTicket: attempt.VerifyChallenge.RiskTicket,
                ActionTicket: attempt.VerifyChallenge.ActionTicket,
                VerifyType: attempt.VerifyChallenge.VerifyType,
                RawHeaderJson: attempt.VerifyChallenge.RawHeaderJson
            );

        return Results.Ok(new PocLoginAttemptResponse(
            Status: attempt.Status.ToString(),
            HttpStatusCode: attempt.HttpStatusCode,
            Retcode: attempt.Retcode,
            Message: attempt.Message,
            Challenge: ToChallengeDto(attempt.Challenge),
            VerifyChallenge: verifyDto,
            SuccessResult: successDetails,
            DiagnosticHeaders: attempt.DiagnosticHeaders,
            RawResponseBody: attempt.RawResponseBody
        ));
    }

    private static AigisSolution? ToAigisSolution(PocAigisSolution? dto) =>
        dto is null
            ? null
            : new AigisSolution(
                SessionId: dto.SessionId,
                GeetestChallenge: dto.GeetestChallenge,
                GeetestValidate: dto.GeetestValidate,
                GeetestSeccode: dto.GeetestSeccode
            );

    private static PocAigisChallenge? ToChallengeDto(AigisChallengeResult? challenge) =>
        challenge is null
            ? null
            : new PocAigisChallenge(
                SessionId: challenge.SessionId,
                MmtType: challenge.MmtType,
                Gt: challenge.GeetestV3?.Gt,
                Challenge: challenge.GeetestV3?.Challenge,
                NewCaptcha: challenge.GeetestV3?.NewCaptcha ?? 1,
                Success: challenge.GeetestV3?.Success ?? 1,
                RawHeaderJson: challenge.RawHeaderJson
            );

    internal static string MaskSecret(string secret)
    {
        if (string.IsNullOrEmpty(secret))
            return string.Empty;

        if (secret.Length <= 8)
            return new string('*', secret.Length);

        return $"{secret[..4]}...{secret[^4..]} (length {secret.Length})";
    }

    public sealed record PocLoginAttemptRequest(
        string Account,
        string Password,
        string? DeviceId,
        PocAigisSolution? AigisSolution,
        string? RiskTicket = null
    );

    public sealed record PocSendEmailOtpRequest(
        string ActionTicket,
        string? DeviceId,
        PocAigisSolution? AigisSolution = null
    );

    public sealed record PocVerifyEmailOtpRequest(
        string Account,
        string Password,
        string? DeviceId,
        string RiskTicket,
        string ActionTicket,
        string EmailCaptcha
    );

    public sealed record PocAigisSolution(
        string SessionId,
        string GeetestChallenge,
        string GeetestValidate,
        string GeetestSeccode
    );

    public sealed record PocAigisChallenge(
        string SessionId,
        int MmtType,
        string? Gt,
        string? Challenge,
        int NewCaptcha,
        int Success,
        string RawHeaderJson
    );

    public sealed record PocVerifyChallenge(
        string RiskTicket,
        string ActionTicket,
        string VerifyType,
        string RawHeaderJson
    );

    public sealed record PocGenshinCharacter(
        string GameRoleId,
        string Nickname,
        int Level,
        string Region,
        string RegionName
    );

    public sealed record PocSuccessDetails(
        string HoyolabUserId,
        string MaskedToken,
        string FullToken,
        string CookieHeader,
        IReadOnlyDictionary<string, string> Cookies,
        string? AccountId,
        bool GameRecordVerified,
        string? GameRecordError,
        IReadOnlyList<PocGenshinCharacter> GenshinCharacters
    );

    public sealed record PocLoginAttemptResponse(
        string Status,
        int HttpStatusCode,
        int? Retcode,
        string? Message,
        PocAigisChallenge? Challenge,
        PocVerifyChallenge? VerifyChallenge,
        PocSuccessDetails? SuccessResult,
        IReadOnlyDictionary<string, string> DiagnosticHeaders,
        string? RawResponseBody
    );

    public sealed record PocVerifierActionResponse(
        string Status,
        int HttpStatusCode,
        int? Retcode,
        string? Message,
        PocAigisChallenge? Challenge,
        string? TicketInfoRawBody,
        IReadOnlyDictionary<string, string> DiagnosticHeaders,
        string? RawResponseBody
    );

    private const string PocHtml = """
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1.0" />
  <title>HoYoLAB Login POC (Dry-Run)</title>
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
    .container {
      max-width: 520px;
      margin: 0 auto;
    }
    .card {
      background: var(--card);
      border: 1px solid var(--border);
      border-radius: 12px;
      padding: 18px;
      margin-bottom: 16px;
    }
    h1 {
      font-size: 1.25rem;
      margin: 0 0 6px;
    }
    .subtitle {
      color: var(--muted);
      font-size: 0.9rem;
      margin: 0 0 14px;
    }
    .banner {
      border-radius: 8px;
      padding: 10px 12px;
      font-size: 0.85rem;
      margin-bottom: 14px;
      background: var(--warn-bg);
      border: 1px solid var(--warn-border);
    }
    .banner.ok {
      background: var(--ok-bg);
      border-color: var(--ok-border);
    }
    .banner.err {
      background: var(--err-bg);
      border-color: var(--err-border);
    }
    label {
      display: block;
      font-size: 0.85rem;
      color: var(--muted);
      margin: 10px 0 5px;
    }
    input[type="text"], input[type="password"] {
      width: 100%;
      padding: 11px 12px;
      border-radius: 8px;
      border: 1px solid var(--border);
      background: #10131a;
      color: var(--text);
      font-size: 1rem;
    }
    .row {
      display: flex;
      gap: 8px;
      align-items: center;
    }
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
      padding: 9px 12px;
      font-size: 0.82rem;
      background: #262c3d;
    }
    #captcha-box {
      margin-top: 10px;
      min-height: 44px;
    }
    pre {
      margin: 8px 0 0;
      padding: 10px;
      background: #10131a;
      border: 1px solid var(--border);
      border-radius: 8px;
      overflow-x: auto;
      font-size: 0.78rem;
      white-space: pre-wrap;
      word-break: break-word;
    }
    ul {
      padding-left: 18px;
      margin: 8px 0 0;
    }
    .hidden { display: none; }
  </style>
</head>
<body>
  <div class="container">
    <div class="card">
      <h1>HoYoLAB Login POC (Phase 1 Dry-Run)</h1>
      <p class="subtitle">Isolated technical verification for GeeTest (<code>x-rpc-aigis</code>) &amp; New-Device Email OTP (<code>x-rpc-verify</code>). Nothing is saved to PostgreSQL.</p>

      <div class="banner">
        <strong>Security &amp; Test Notice:</strong> Use a test HoYoLAB account. Credentials are sent over this session to memory only, never logged or persisted to the database.
      </div>

      <form id="login-form">
        <label for="account">HoYoLAB Username or Email</label>
        <input id="account" name="account" type="text" autocomplete="username" required />

        <label for="password">Password</label>
        <input id="password" name="password" type="password" autocomplete="current-password" required />

        <label for="device-id">Session Device ID (<code>x-rpc-device_id</code>)</label>
        <div class="row">
          <input id="device-id" name="deviceId" type="text" readonly />
          <button type="button" id="regen-device" class="secondary">New UUID</button>
        </div>

        <button type="submit" id="submit-btn">Test Sign In</button>
      </form>

      <div id="captcha-section" class="hidden">
        <label>GeeTest Verification Required — tap the button below and solve the puzzle:</label>
        <div id="captcha-box"></div>
      </div>

      <div id="otp-section" class="hidden">
        <label for="otp-code">New Device Verification — Enter Email Verification Code</label>
        <p id="otp-status" class="subtitle"></p>
        <div class="row">
          <input id="otp-code" type="text" inputmode="numeric" autocomplete="one-time-code" placeholder="6-digit code from email" />
          <button type="button" id="resend-otp-btn" class="secondary">Send / Resend</button>
        </div>
        <button type="button" id="verify-otp-btn">Verify Email Code &amp; Complete Sign In</button>
      </div>
    </div>

    <div id="result-card" class="card hidden">
      <div id="result-banner" class="banner"></div>
      <div id="success-details" class="hidden"></div>
      <label>Diagnostic Output (safe to share, contains no password/full token)</label>
      <pre id="diagnostic-pre"></pre>
    </div>
  </div>

  <script src="https://static.geetest.com/static/tools/gt.js"></script>
  <script>
    (function () {
      const form = document.getElementById("login-form");
      const accountInput = document.getElementById("account");
      const passwordInput = document.getElementById("password");
      const deviceIdInput = document.getElementById("device-id");
      const regenBtn = document.getElementById("regen-device");
      const submitBtn = document.getElementById("submit-btn");
      const captchaSection = document.getElementById("captcha-section");
      const captchaBox = document.getElementById("captcha-box");
      const otpSection = document.getElementById("otp-section");
      const otpStatus = document.getElementById("otp-status");
      const otpCodeInput = document.getElementById("otp-code");
      const resendOtpBtn = document.getElementById("resend-otp-btn");
      const verifyOtpBtn = document.getElementById("verify-otp-btn");
      const resultCard = document.getElementById("result-card");
      const resultBanner = document.getElementById("result-banner");
      const successDetails = document.getElementById("success-details");
      const diagnosticPre = document.getElementById("diagnostic-pre");

      let activeVerifyChallenge = null;

      function generateUuid() {
        if (window.crypto && typeof window.crypto.randomUUID === "function") {
          return window.crypto.randomUUID();
        }
        return "xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx".replace(/[xy]/g, function (c) {
          const r = Math.random() * 16 | 0;
          const v = c === "x" ? r : (r & 0x3 | 0x8);
          return v.toString(16);
        });
      }

      deviceIdInput.value = generateUuid();
      regenBtn.addEventListener("click", function () {
        deviceIdInput.value = generateUuid();
      });

      function setBanner(text, kind) {
        resultCard.classList.remove("hidden");
        resultBanner.className = "banner" + (kind ? " " + kind : "");
        resultBanner.textContent = text;
      }

      function copyFromInput(inputEl, btnEl) {
        inputEl.focus();
        inputEl.select();
        if (typeof inputEl.setSelectionRange === "function") {
          inputEl.setSelectionRange(0, inputEl.value.length);
        }

        const markCopied = function () {
          const orig = btnEl.textContent;
          btnEl.textContent = "Copied!";
          setTimeout(function () { btnEl.textContent = orig; }, 1500);
        };

        if (window.isSecureContext && navigator.clipboard && typeof navigator.clipboard.writeText === "function") {
          navigator.clipboard.writeText(inputEl.value).then(markCopied).catch(function () {
            document.execCommand("copy");
            markCopied();
          });
        } else {
          document.execCommand("copy");
          markCopied();
        }
      }

      function addCopyField(container, labelText, valueText) {
        const lbl = document.createElement("label");
        lbl.textContent = labelText;
        container.appendChild(lbl);

        const row = document.createElement("div");
        row.className = "row";

        const input = document.createElement("input");
        input.type = "text";
        input.readOnly = true;
        input.value = valueText || "";

        const btn = document.createElement("button");
        btn.type = "button";
        btn.className = "secondary";
        btn.textContent = "Copy";
        btn.addEventListener("click", function () {
          copyFromInput(input, btn);
        });

        row.appendChild(input);
        row.appendChild(btn);
        container.appendChild(row);
      }

      function renderDiagnostic(data) {
        const sanitized = Object.assign({}, data);
        if (sanitized.successResult) {
          sanitized.successResult = Object.assign({}, sanitized.successResult, {
            fullToken: "[displayed in copy fields above]",
            cookieHeader: "[displayed in copy fields above]",
            cookies: Object.keys(sanitized.successResult.cookies || {})
          });
        }
        diagnosticPre.textContent = JSON.stringify(sanitized, null, 2);
      }

      function renderSuccess(details) {
        successDetails.innerHTML = "";
        successDetails.classList.remove("hidden");

        const summary = document.createElement("p");
        summary.textContent =
          "ltuid_v2: " + details.hoyolabUserId +
          " | GetGameRecordCard verified: " + details.gameRecordVerified;
        successDetails.appendChild(summary);

        addCopyField(successDetails, "Hoyolab User ID (ltuid_v2)", details.hoyolabUserId);
        addCopyField(successDetails, "Hoyolab Token (ltoken_v2)", details.fullToken);

        if (details.cookies && typeof details.cookies === "object") {
          Object.keys(details.cookies).forEach(function (key) {
            if (key !== "ltuid_v2" && key !== "ltoken_v2") {
              addCopyField(successDetails, "Cookie: " + key, details.cookies[key]);
            }
          });
        }

        if (details.cookieHeader) {
          addCopyField(successDetails, "Full Cookie Header", details.cookieHeader);
        }

        if (details.gameRecordError) {
          const errP = document.createElement("p");
          errP.textContent = "GameRecord verification error: " + details.gameRecordError;
          successDetails.appendChild(errP);
        }

        if (Array.isArray(details.genshinCharacters) && details.genshinCharacters.length > 0) {
          const ul = document.createElement("ul");
          details.genshinCharacters.forEach(function (ch) {
            const li = document.createElement("li");
            li.textContent = ch.nickname + " (UID: " + ch.gameRoleId + ", Lv." + ch.level + ", " + ch.regionName + ")";
            ul.appendChild(li);
          });
          successDetails.appendChild(ul);
        }
      }

      function renderGeetest(challenge, onSolved) {
        captchaSection.classList.remove("hidden");
        captchaBox.innerHTML = "";

        if (typeof window.initGeetest !== "function") {
          setBanner("Failed to load GeeTest SDK (https://static.geetest.com/static/tools/gt.js). Check network/adblocker.", "err");
          return;
        }

        if (challenge.mmtType !== 1 || !challenge.gt || !challenge.challenge) {
          setBanner("Unsupported Aigis challenge mmt_type=" + challenge.mmtType + ". See diagnostic output below.", "err");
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
              setBanner("GeeTest finished without validation tokens.", "err");
              return;
            }
            onSolved({
              sessionId: challenge.sessionId,
              geetestChallenge: result.geetest_challenge,
              geetestValidate: result.geetest_validate,
              geetestSeccode: result.geetest_seccode
            });
          });

          captchaObj.onError(function (err) {
            setBanner("GeeTest widget error: " + JSON.stringify(err), "err");
          });

          captchaObj.onClose(function () {
            setBanner("GeeTest popup closed before completion. Tap the GeeTest button to retry.", "");
          });
        });
      }

      async function sendEmailOtp(aigisSolution) {
        if (!activeVerifyChallenge) return;

        resendOtpBtn.disabled = true;
        otpStatus.textContent = "Requesting HoYoLAB to send verification code to your email...";

        try {
          const response = await fetch("/poc/hoyolab-login/send-email-otp", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
              actionTicket: activeVerifyChallenge.actionTicket,
              deviceId: deviceIdInput.value,
              aigisSolution: aigisSolution
            })
          });

          const data = await response.json();
          renderDiagnostic(data);

          if (data.status === "Succeeded") {
            captchaSection.classList.add("hidden");
            otpStatus.textContent = "Email code sent! Check your inbox/spam folder and enter the code below.";
            setBanner("Verification code sent to your email. Enter the code to complete login.", "");
          } else if (data.status === "CaptchaRequired" && data.challenge) {
            otpStatus.textContent = "Please complete the GeeTest check to send the email code.";
            setBanner("HoYoLAB requested GeeTest before sending Email OTP.", "");
            renderGeetest(data.challenge, function (sol) {
              sendEmailOtp(sol);
            });
          } else {
            otpStatus.textContent = "Failed to send code (" + data.retcode + "): " + (data.message || "");
            setBanner("Failed to send Email OTP: " + (data.message || data.status), "err");
          }
        } catch (err) {
          otpStatus.textContent = "Error sending code.";
          setBanner("Request error: " + (err && err.message ? err.message : String(err)), "err");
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
          const response = await fetch("/poc/hoyolab-login/verify-email-otp", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
              account: accountInput.value,
              password: passwordInput.value,
              deviceId: deviceIdInput.value,
              riskTicket: activeVerifyChallenge.riskTicket,
              actionTicket: activeVerifyChallenge.actionTicket,
              emailCaptcha: code
            })
          });

          const data = await response.json();
          renderDiagnostic(data);

          if (data.status === "Succeeded" && data.successResult) {
            otpSection.classList.add("hidden");
            captchaSection.classList.add("hidden");
            setBanner("Login succeeded and verified! (Dry-run: nothing saved to DB.)", "ok");
            renderSuccess(data.successResult);
          } else if (data.status === "CaptchaRequired" && data.challenge) {
            setBanner("HoYoLAB requested another GeeTest check after OTP. Complete the puzzle.", "");
            renderGeetest(data.challenge, function (sol) {
              submitAttempt(sol, activeVerifyChallenge.riskTicket);
            });
          } else {
            setBanner("OTP/Login failed (retcode " + data.retcode + "): " + (data.message || data.status), "err");
          }
        } catch (err) {
          setBanner("Request error: " + (err && err.message ? err.message : String(err)), "err");
        } finally {
          verifyOtpBtn.disabled = false;
        }
      }

      async function submitAttempt(aigisSolution, riskTicket) {
        submitBtn.disabled = true;
        successDetails.classList.add("hidden");
        if (!aigisSolution && !riskTicket) {
          captchaSection.classList.add("hidden");
          captchaBox.innerHTML = "";
          otpSection.classList.add("hidden");
          activeVerifyChallenge = null;
        }

        try {
          const response = await fetch("/poc/hoyolab-login/attempt", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({
              account: accountInput.value,
              password: passwordInput.value,
              deviceId: deviceIdInput.value,
              aigisSolution: aigisSolution,
              riskTicket: riskTicket || null
            })
          });

          const data = await response.json();
          renderDiagnostic(data);

          if (data.status === "Succeeded" && data.successResult) {
            captchaSection.classList.add("hidden");
            otpSection.classList.add("hidden");
            setBanner("Login succeeded and verified! (Dry-run: nothing saved to DB.)", "ok");
            renderSuccess(data.successResult);
          } else if (data.status === "CaptchaRequired" && data.challenge) {
            setBanner("HoYoLAB requested GeeTest verification (retcode " + data.retcode + "). Complete the puzzle.", "");
            renderGeetest(data.challenge, function (sol) {
              submitAttempt(sol, riskTicket);
            });
          } else if (data.status === "VerificationRequired" && data.verifyChallenge) {
            captchaSection.classList.add("hidden");
            activeVerifyChallenge = data.verifyChallenge;
            otpSection.classList.remove("hidden");
            otpCodeInput.value = "";
            setBanner("New device verification required (" + data.retcode + "). Requesting email code...", "");
            await sendEmailOtp(null);
          } else {
            captchaSection.classList.add("hidden");
            setBanner("Login attempt returned status '" + data.status + "' (retcode " + data.retcode + "): " + (data.message || ""), "err");
          }
        } catch (err) {
          setBanner("Request error: " + (err && err.message ? err.message : String(err)), "err");
        } finally {
          submitBtn.disabled = false;
        }
      }

      form.addEventListener("submit", function (e) {
        e.preventDefault();
        submitAttempt(null, null);
      });

      resendOtpBtn.addEventListener("click", function () {
        sendEmailOtp(null);
      });

      verifyOtpBtn.addEventListener("click", function () {
        verifyEmailOtp();
      });
    })();
  </script>
</body>
</html>
""";
}
