using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Configuration;
using HoyolabHttpClient;
using HoyolabHttpClient.Responses.GameRecordCard;
using HoyolabHttpClient.Responses.WebLoginByPassword;
using Microsoft.Extensions.Options;

namespace GitcgNetCord.MainApp.Infrastructure;

public enum WebAuthStepStatus
{
    PendingLogin,
    Linked,
    CharacterSelectionRequired,
    CaptchaRequired,
    VerificationRequired,
    OtpSent,
    NoGenshinCharacters,
    AlreadyLinkedConflict,
    SessionExpired,
    InvalidState,
    RateLimited,
    ValidationError,
    Disabled,
    Failed
}

public sealed record WebAuthPageLoadResult(
    WebAuthStepStatus Status,
    string? Message = null,
    DateTimeOffset? ExpiresAtUtc = null,
    IReadOnlyList<WebAuthSelectableCharacter>? Characters = null
);

public sealed record WebAuthWorkflowResult(
    WebAuthStepStatus Status,
    string Message,
    AigisChallengeResult? Challenge = null,
    RiskVerifyChallenge? VerifyChallenge = null,
    string? MaskedEmail = null,
    bool DiscordNotified = false,
    GameRecord? LinkedCharacter = null,
    IReadOnlyList<WebAuthSelectableCharacter>? Characters = null
);

public sealed class HoyolabWebAuthWorkflowService(
    HoyolabWebAuthSessionStore sessionStore,
    HoyolabHttpClientService hoyolab,
    HoyolabWebAuthCompletionService completionService,
    HoyolabAccountService hoyolabAccountService,
    IOptions<HoyolabWebAuthOptions> options,
    ILogger<HoyolabWebAuthWorkflowService> logger
)
{
    private const string ExpiredMessage =
        "This login link has expired or already been used. Please return to Discord and run /hoyolab add to request a new link.";

    private const string DisabledMessage =
        "Web password login is not enabled on this bot instance. Please close this page and choose Enter Token Manually in Discord.";

    public async Task<WebAuthPageLoadResult> LoadSessionAsync(
        string? sessionId,
        CancellationToken cancellationToken = default
    )
    {
        if (!options.Value.TryGetPublicBaseUri(out _))
        {
            return new WebAuthPageLoadResult(WebAuthStepStatus.Disabled, DisabledMessage);
        }

        var session = await sessionStore.GetSessionAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return new WebAuthPageLoadResult(WebAuthStepStatus.SessionExpired, ExpiredMessage);
        }

        if (session.State == HoyolabWebAuthSessionState.PendingCharacterSelection && session.GameRecords is not null)
        {
            var existing = await hoyolabAccountService.GetHoyolabAccountsAsync(session.DiscordUserId);
            var existingUids = existing.Select(x => x.GameRoleId).ToHashSet(StringComparer.Ordinal);
            var characters = session.GameRecords
                .Select(x => new WebAuthSelectableCharacter(
                    GameRoleId: x.GameRoleId,
                    Nickname: x.Nickname,
                    Level: x.Level,
                    Region: x.Region,
                    RegionName: x.RegionName,
                    IsAlreadyLinked: existingUids.Contains(x.GameRoleId)
                ))
                .ToList();

            return new WebAuthPageLoadResult(
                WebAuthStepStatus.CharacterSelectionRequired,
                "Select the Genshin Impact character you want to link.",
                session.ExpiresAtUtc,
                characters
            );
        }

        return new WebAuthPageLoadResult(
            WebAuthStepStatus.PendingLogin,
            ExpiresAtUtc: session.ExpiresAtUtc
        );
    }

    public async Task<WebAuthWorkflowResult> LoginAsync(
        string? sessionId,
        string? account,
        string? password,
        AigisSolution? aigisSolution = null,
        string? riskTicket = null,
        CancellationToken cancellationToken = default
    )
    {
        if (ValidateWorkflowPreconditions(
                "Session, HoYoLAB username/email, and password are required.",
                sessionId,
                account,
                password) is { } preconditionError)
        {
            return preconditionError;
        }

        var (session, sessionError) = await TryResolvePendingSessionAsync(
            sessionId!,
            incrementSessionAttempt: true,
            invalidStateMessage: "This session is already awaiting character selection.",
            sessionRateLimitMessage: "Too many login attempts for this link. Please generate a new link from Discord.",
            userRateLimitMessage: "You have made too many login attempts. Please wait a few minutes and try again.",
            cancellationToken
        );
        if (sessionError is not null || session is null)
        {
            return sessionError!;
        }

        var attempt = await hoyolab.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest(
                Account: account!.Trim(),
                Password: password!,
                DeviceId: session.DeviceId,
                AigisSolution: aigisSolution,
                RiskVerifySolution: string.IsNullOrWhiteSpace(riskTicket)
                    ? null
                    : new RiskVerifySolution(riskTicket.Trim())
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

        return await MapLoginAttemptAsync(session, attempt, cancellationToken);
    }

    public async Task<WebAuthWorkflowResult> SendEmailOtpAsync(
        string? sessionId,
        string? actionTicket,
        AigisSolution? aigisSolution = null,
        CancellationToken cancellationToken = default
    )
    {
        if (ValidateWorkflowPreconditions(
                "Session and verification ticket are required.",
                sessionId,
                actionTicket) is { } preconditionError)
        {
            return preconditionError;
        }

        var (session, sessionError) = await TryResolvePendingSessionAsync(
            sessionId!,
            incrementSessionAttempt: false,
            invalidStateMessage: "This session is no longer awaiting login verification.",
            sessionRateLimitMessage: null,
            userRateLimitMessage: "You have made too many verification requests. Please wait a few minutes and try again.",
            cancellationToken
        );
        if (sessionError is not null || session is null)
        {
            return sessionError!;
        }

        var ticket = actionTicket!.Trim();
        var info = await hoyolab.GetActionTicketInfoAsync(ticket, session.DeviceId, cancellationToken);
        var send = await hoyolab.CreateEmailCaptchaByActionTicketAsync(
            ticket,
            session.DeviceId,
            aigisSolution,
            cancellationToken
        );

        logger.LogInformation(
            "HoYoLAB web auth send-email-otp completed for DiscordUserId={DiscordUserId}, Status={Status}, HttpStatusCode={HttpStatusCode}, Retcode={Retcode}",
            session.DiscordUserId,
            send.Status,
            send.HttpStatusCode,
            send.Retcode
        );

        return MapSendEmailOtpResult(send, info.MaskedEmail);
    }

    public async Task<WebAuthWorkflowResult> VerifyEmailOtpAndLoginAsync(
        string? sessionId,
        string? account,
        string? password,
        string? riskTicket,
        string? actionTicket,
        string? emailCaptcha,
        CancellationToken cancellationToken = default
    )
    {
        if (ValidateWorkflowPreconditions(
                "All verification fields and your email code are required.",
                sessionId,
                account,
                password,
                riskTicket,
                actionTicket,
                emailCaptcha) is { } preconditionError)
        {
            return preconditionError;
        }

        var (session, sessionError) = await TryResolvePendingSessionAsync(
            sessionId!,
            incrementSessionAttempt: true,
            invalidStateMessage: "This session is already awaiting character selection.",
            sessionRateLimitMessage: "Too many verification attempts for this link. Please generate a new link from Discord.",
            userRateLimitMessage: "You have made too many verification attempts. Please wait a few minutes and try again.",
            cancellationToken
        );
        if (sessionError is not null || session is null)
        {
            return sessionError!;
        }

        var verify = await hoyolab.VerifyEmailOtpByActionTicketAsync(
            actionTicket!.Trim(),
            emailCaptcha!.Trim(),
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
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.Failed,
                string.IsNullOrWhiteSpace(verify.Message)
                    ? "Email verification code was rejected. Please check and try again."
                    : verify.Message
            );
        }

        var loginAttempt = await hoyolab.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest(
                Account: account!.Trim(),
                Password: password!,
                DeviceId: session.DeviceId,
                RiskVerifySolution: new RiskVerifySolution(riskTicket!.Trim())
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

        return await MapLoginAttemptAsync(session, loginAttempt, cancellationToken);
    }

    private WebAuthWorkflowResult? ValidateWorkflowPreconditions(
        string validationMessage,
        params string?[] requiredValues
    )
    {
        if (!options.Value.TryGetPublicBaseUri(out _))
        {
            return new WebAuthWorkflowResult(WebAuthStepStatus.Disabled, DisabledMessage);
        }

        return Array.Exists(requiredValues, string.IsNullOrWhiteSpace)
            ? new WebAuthWorkflowResult(WebAuthStepStatus.ValidationError, validationMessage)
            : null;
    }

    private async Task<(HoyolabWebAuthSession? Session, WebAuthWorkflowResult? Error)> TryResolvePendingSessionAsync(
        string sessionId,
        bool incrementSessionAttempt,
        string invalidStateMessage,
        string? sessionRateLimitMessage,
        string userRateLimitMessage,
        CancellationToken cancellationToken
    )
    {
        var trimmedSessionId = sessionId.Trim();
        var (attemptAllowed, session) = incrementSessionAttempt
            ? await sessionStore.TryIncrementSessionAttemptAsync(trimmedSessionId, cancellationToken)
            : (true, await sessionStore.GetSessionAsync(trimmedSessionId, cancellationToken));

        if (session is null)
        {
            return (null, new WebAuthWorkflowResult(WebAuthStepStatus.SessionExpired, ExpiredMessage));
        }

        if (session.State != HoyolabWebAuthSessionState.PendingLogin)
        {
            return (null, new WebAuthWorkflowResult(WebAuthStepStatus.InvalidState, invalidStateMessage));
        }

        if (!attemptAllowed)
        {
            return (null, new WebAuthWorkflowResult(WebAuthStepStatus.RateLimited, sessionRateLimitMessage!));
        }

        var userRateLimit = await sessionStore.CheckAndConsumeUserAttemptAsync(session.DiscordUserId, cancellationToken);
        if (!userRateLimit.Allowed)
        {
            return (null, new WebAuthWorkflowResult(WebAuthStepStatus.RateLimited, userRateLimitMessage));
        }

        return (session, null);
    }

    private static WebAuthWorkflowResult MapSendEmailOtpResult(VerifierActionResult send, string? maskedEmail)
    {
        if (send.Status == WebLoginAttemptStatus.Succeeded)
        {
            var hint = string.IsNullOrWhiteSpace(maskedEmail) ? string.Empty : $" ({maskedEmail})";
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.OtpSent,
                $"Verification code sent to your email{hint}. Please check your inbox or spam folder.",
                MaskedEmail: maskedEmail
            );
        }

        if (send.Status == WebLoginAttemptStatus.CaptchaRequired && send.Challenge is not null)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.CaptchaRequired,
                "Please complete the verification puzzle to send the email code.",
                Challenge: send.Challenge,
                MaskedEmail: maskedEmail
            );
        }

        return new WebAuthWorkflowResult(
            WebAuthStepStatus.Failed,
            string.IsNullOrWhiteSpace(send.Message) ? "Failed to send email verification code." : send.Message,
            MaskedEmail: maskedEmail
        );
    }

    public async Task<WebAuthWorkflowResult> SelectCharacterAsync(
        string? sessionId,
        string? gameRoleId,
        CancellationToken cancellationToken = default
    )
    {
        if (!options.Value.TryGetPublicBaseUri(out _))
        {
            return new WebAuthWorkflowResult(WebAuthStepStatus.Disabled, DisabledMessage);
        }

        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(gameRoleId))
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.ValidationError,
                "Session and character UID are required."
            );
        }

        var completion = await completionService.CompleteCharacterSelectionAsync(
            sessionId.Trim(),
            gameRoleId.Trim(),
            cancellationToken
        );

        return MapCompletionResult(completion);
    }

    private async Task<WebAuthWorkflowResult> MapLoginAttemptAsync(
        HoyolabWebAuthSession session,
        WebLoginAttemptResult attempt,
        CancellationToken cancellationToken
    )
    {
        if (attempt.Status == WebLoginAttemptStatus.CaptchaRequired && attempt.Challenge is not null)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.CaptchaRequired,
                "Please complete the verification puzzle.",
                Challenge: attempt.Challenge
            );
        }

        if (attempt.Status == WebLoginAttemptStatus.VerificationRequired && attempt.VerifyChallenge is not null)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.VerificationRequired,
                string.IsNullOrWhiteSpace(attempt.Message)
                    ? "New device verification is required. Sending a verification code to your email."
                    : attempt.Message,
                VerifyChallenge: attempt.VerifyChallenge
            );
        }

        if (attempt.Status == WebLoginAttemptStatus.Succeeded && attempt.Authorize is not null)
        {
            var completion = await completionService.CompleteAfterLoginAsync(
                session,
                attempt.Authorize,
                cancellationToken
            );
            return MapCompletionResult(completion);
        }

        return new WebAuthWorkflowResult(
            WebAuthStepStatus.Failed,
            MapSafeLoginErrorMessage(attempt)
        );
    }

    private static WebAuthWorkflowResult MapCompletionResult(WebAuthCompletionResult completion)
    {
        var status = completion.Outcome switch
        {
            WebAuthCompletionOutcome.Linked => WebAuthStepStatus.Linked,
            WebAuthCompletionOutcome.CharacterSelectionRequired => WebAuthStepStatus.CharacterSelectionRequired,
            WebAuthCompletionOutcome.NoGenshinCharacters => WebAuthStepStatus.NoGenshinCharacters,
            WebAuthCompletionOutcome.SessionInvalidOrExpired => WebAuthStepStatus.SessionExpired,
            WebAuthCompletionOutcome.AlreadyLinkedConflict => WebAuthStepStatus.AlreadyLinkedConflict,
            _ => WebAuthStepStatus.Failed
        };

        return new WebAuthWorkflowResult(
            Status: status,
            Message: completion.Message,
            DiscordNotified: completion.DiscordNotified,
            LinkedCharacter: completion.LinkedCharacter,
            Characters: completion.SelectableCharacters
        );
    }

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
}
