using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HoyolabHttpClient.Responses.WebLoginByPassword;

internal sealed record VerifyHeaderEnvelope
{
    [JsonPropertyName("risk_ticket")]
    public string RiskTicket { get; init; } = string.Empty;

    [JsonPropertyName("verify_str")]
    public string VerifyStr { get; init; } = string.Empty;
}

internal sealed record VerifyStrPayload
{
    [JsonPropertyName("ticket")]
    public string Ticket { get; init; } = string.Empty;

    [JsonPropertyName("verify_type")]
    public string VerifyType { get; init; } = string.Empty;
}

public sealed record RiskVerifyChallenge(
    string RiskTicket,
    string ActionTicket,
    string VerifyType,
    string RawHeaderJson
)
{
    public static RiskVerifyChallenge? TryParse(string? rawHeader)
    {
        if (string.IsNullOrWhiteSpace(rawHeader))
            return null;

        try
        {
            var envelope = JsonSerializer.Deserialize<VerifyHeaderEnvelope>(rawHeader);
            if (envelope is null || string.IsNullOrWhiteSpace(envelope.RiskTicket))
                return null;

            var verifyStr = string.IsNullOrWhiteSpace(envelope.VerifyStr)
                ? null
                : JsonSerializer.Deserialize<VerifyStrPayload>(envelope.VerifyStr);

            if (verifyStr is null || string.IsNullOrWhiteSpace(verifyStr.Ticket))
                return null;

            return new RiskVerifyChallenge(
                RiskTicket: envelope.RiskTicket,
                ActionTicket: verifyStr.Ticket,
                VerifyType: verifyStr.VerifyType,
                RawHeaderJson: rawHeader
            );
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed record RiskVerifySolution(string RiskTicket)
{
    public string ToHeaderValue() => JsonSerializer.Serialize(new { risk_ticket = RiskTicket });
}

public sealed record VerifierActionResult(
    WebLoginAttemptStatus Status,
    int HttpStatusCode,
    int? Retcode,
    string? Message,
    AigisChallengeResult? Challenge,
    IReadOnlyDictionary<string, string> DiagnosticHeaders,
    string? RawResponseBody,
    string? MaskedEmail = null
);
