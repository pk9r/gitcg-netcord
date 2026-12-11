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
        if (!options.Value.TryGetPublicBaseUri(out _))
        {
            return new WebAuthWorkflowResult(WebAuthStepStatus.Disabled, DisabledMessage);
        }

        if (string.IsNullOrWhiteSpace(sessionId)
            || string.IsNullOrWhiteSpace(account)
            || string.IsNullOrWhiteSpace(password))
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.ValidationError,
                "Session, HoYoLAB username/email, and password are required."
            );
        }

        var (attemptAllowed, session) = await sessionStore.TryIncrementSessionAttemptAsync(
            sessionId.Trim(),
            cancellationToken
        );

        if (session is null)
        {
            return new WebAuthWorkflowResult(WebAuthStepStatus.SessionExpired, ExpiredMessage);
        }

        if (session.State != HoyolabWebAuthSessionState.PendingLogin)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.InvalidState,
                "This session is already awaiting character selection."
            );
        }

        if (!attemptAllowed)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.RateLimited,
                "Too many login attempts for this link. Please generate a new link from Discord."
            );
        }

        var userRateLimit = await sessionStore.CheckAndConsumeUserAttemptAsync(session.DiscordUserId, cancellationToken);
        if (!userRateLimit.Allowed)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.RateLimited,
                "You have made too many login attempts. Please wait a few minutes and try again."
            );
        }

        var attempt = await hoyolab.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest(
                Account: account.Trim(),
                Password: password,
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
        if (!options.Value.TryGetPublicBaseUri(out _))
        {
            return new WebAuthWorkflowResult(WebAuthStepStatus.Disabled, DisabledMessage);
        }

        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(actionTicket))
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.ValidationError,
                "Session and verification ticket are required."
            );
        }

        var session = await sessionStore.GetSessionAsync(sessionId.Trim(), cancellationToken);
        if (session is null)
        {
            return new WebAuthWorkflowResult(WebAuthStepStatus.SessionExpired, ExpiredMessage);
        }

        if (session.State != HoyolabWebAuthSessionState.PendingLogin)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.InvalidState,
                "This session is no longer awaiting login verification."
            );
        }

        var userRateLimit = await sessionStore.CheckAndConsumeUserAttemptAsync(session.DiscordUserId, cancellationToken);
        if (!userRateLimit.Allowed)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.RateLimited,
                "You have made too many verification requests. Please wait a few minutes and try again."
            );
        }

        var ticket = actionTicket.Trim();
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

        if (send.Status == WebLoginAttemptStatus.Succeeded)
        {
            var hint = string.IsNullOrWhiteSpace(info.MaskedEmail) ? string.Empty : $" ({info.MaskedEmail})";
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.OtpSent,
                $"Verification code sent to your email{hint}. Please check your inbox or spam folder.",
                MaskedEmail: info.MaskedEmail
            );
        }

        if (send.Status == WebLoginAttemptStatus.CaptchaRequired && send.Challenge is not null)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.CaptchaRequired,
                "Please complete the verification puzzle to send the email code.",
                Challenge: send.Challenge,
                MaskedEmail: info.MaskedEmail
            );
        }

        return new WebAuthWorkflowResult(
            WebAuthStepStatus.Failed,
            string.IsNullOrWhiteSpace(send.Message) ? "Failed to send email verification code." : send.Message,
            MaskedEmail: info.MaskedEmail
        );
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
        if (!options.Value.TryGetPublicBaseUri(out _))
        {
            return new WebAuthWorkflowResult(WebAuthStepStatus.Disabled, DisabledMessage);
        }

        if (string.IsNullOrWhiteSpace(sessionId)
            || string.IsNullOrWhiteSpace(account)
            || string.IsNullOrWhiteSpace(password)
            || string.IsNullOrWhiteSpace(riskTicket)
            || string.IsNullOrWhiteSpace(actionTicket)
            || string.IsNullOrWhiteSpace(emailCaptcha))
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.ValidationError,
                "All verification fields and your email code are required."
            );
        }

        var (attemptAllowed, session) = await sessionStore.TryIncrementSessionAttemptAsync(
            sessionId.Trim(),
            cancellationToken
        );

        if (session is null)
        {
            return new WebAuthWorkflowResult(WebAuthStepStatus.SessionExpired, ExpiredMessage);
        }

        if (session.State != HoyolabWebAuthSessionState.PendingLogin)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.InvalidState,
                "This session is already awaiting character selection."
            );
        }

        if (!attemptAllowed)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.RateLimited,
                "Too many verification attempts for this link. Please generate a new link from Discord."
            );
        }

        var userRateLimit = await sessionStore.CheckAndConsumeUserAttemptAsync(session.DiscordUserId, cancellationToken);
        if (!userRateLimit.Allowed)
        {
            return new WebAuthWorkflowResult(
                WebAuthStepStatus.RateLimited,
                "You have made too many verification attempts. Please wait a few minutes and try again."
            );
        }

        var verify = await hoyolab.VerifyEmailOtpByActionTicketAsync(
            actionTicket.Trim(),
            emailCaptcha.Trim(),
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
                Account: account.Trim(),
                Password: password,
                DeviceId: session.DeviceId,
                RiskVerifySolution: new RiskVerifySolution(riskTicket.Trim())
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
