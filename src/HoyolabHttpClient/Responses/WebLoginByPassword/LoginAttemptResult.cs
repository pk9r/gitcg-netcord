using System.Collections.Generic;

namespace HoyolabHttpClient.Responses.WebLoginByPassword;

public enum WebLoginAttemptStatus
{
    Succeeded,
    CaptchaRequired,
    VerificationRequired,
    Failed
}

public sealed record WebLoginByPasswordRequest(
    string Account,
    string Password,
    string? DeviceId = null,
    AigisSolution? AigisSolution = null,
    RiskVerifySolution? RiskVerifySolution = null
);

public sealed record WebLoginAttemptResult(
    WebLoginAttemptStatus Status,
    int HttpStatusCode,
    int? Retcode,
    string? Message,
    HoyolabAuthorize? Authorize,
    Data? Data,
    AigisChallengeResult? Challenge,
    RiskVerifyChallenge? VerifyChallenge,
    IReadOnlyDictionary<string, string> DiagnosticHeaders,
    string? RawResponseBody,
    IReadOnlyDictionary<string, string>? Cookies = null
);
