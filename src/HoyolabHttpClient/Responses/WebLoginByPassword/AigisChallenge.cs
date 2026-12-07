using System;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HoyolabHttpClient.Responses.WebLoginByPassword;

internal sealed record AigisHeaderEnvelope
{
    [JsonPropertyName("session_id")]
    public string SessionId { get; init; } = string.Empty;

    [JsonPropertyName("mmt_type")]
    public int MmtType { get; init; }

    [JsonPropertyName("data")]
    public string Data { get; init; } = string.Empty;
}

public sealed record GeetestV3ChallengeData
{
    [JsonPropertyName("success")]
    public int Success { get; init; }

    [JsonPropertyName("gt")]
    public string Gt { get; init; } = string.Empty;

    [JsonPropertyName("challenge")]
    public string Challenge { get; init; } = string.Empty;

    [JsonPropertyName("new_captcha")]
    public int NewCaptcha { get; init; }
}

public sealed record AigisChallengeResult(
    string SessionId,
    int MmtType,
    GeetestV3ChallengeData? GeetestV3,
    string RawDataJson,
    string RawHeaderJson
)
{
    public static AigisChallengeResult? TryParse(string? rawHeader)
    {
        if (string.IsNullOrWhiteSpace(rawHeader))
            return null;

        try
        {
            var envelope = JsonSerializer.Deserialize<AigisHeaderEnvelope>(rawHeader);
            if (envelope is null || string.IsNullOrWhiteSpace(envelope.SessionId))
                return null;

            GeetestV3ChallengeData? geetestV3 = null;
            if (envelope.MmtType == 1 && !string.IsNullOrWhiteSpace(envelope.Data))
            {
                geetestV3 = JsonSerializer.Deserialize<GeetestV3ChallengeData>(envelope.Data);
            }

            return new AigisChallengeResult(
                SessionId: envelope.SessionId,
                MmtType: envelope.MmtType,
                GeetestV3: geetestV3,
                RawDataJson: envelope.Data,
                RawHeaderJson: rawHeader
            );
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed record AigisSolution(
    string SessionId,
    string GeetestChallenge,
    string GeetestValidate,
    string GeetestSeccode
)
{
    public string ToHeaderValue()
    {
        var payload = new
        {
            geetest_challenge = GeetestChallenge,
            geetest_validate = GeetestValidate,
            geetest_seccode = GeetestSeccode
        };

        var json = JsonSerializer.Serialize(payload);
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        return $"{SessionId};{encoded}";
    }
}
