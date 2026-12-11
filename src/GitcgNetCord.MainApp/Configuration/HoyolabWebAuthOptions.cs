using System.ComponentModel.DataAnnotations;

namespace GitcgNetCord.MainApp.Configuration;

public sealed class HoyolabWebAuthOptions : IValidatableObject
{
    public const string ConfigurationSectionName = "HoyolabWebAuth";

    public string? PublicBaseUrl { get; set; }

    [Range(1, 60)]
    public int SessionTtlMinutes { get; set; } = 5;

    [Range(1, 20)]
    public int MaxLoginAttemptsPerSession { get; set; } = 5;

    [Range(1, 100)]
    public int UserRateLimitMaxAttempts { get; set; } = 10;

    [Range(1, 120)]
    public int UserRateLimitWindowMinutes { get; set; } = 10;

    public bool TryGetPublicBaseUri(out Uri? baseUri)
    {
        baseUri = null;
        if (string.IsNullOrWhiteSpace(PublicBaseUrl))
            return false;

        var trimmed = PublicBaseUrl.Trim().TrimEnd('/') + "/";
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed))
            return false;

        if (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
            return false;

        baseUri = parsed;
        return true;
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(PublicBaseUrl) && !TryGetPublicBaseUri(out _))
        {
            yield return new ValidationResult(
                "HoyolabWebAuth:PublicBaseUrl must be an absolute http or https URI when specified.",
                [nameof(PublicBaseUrl)]
            );
        }
    }
}
