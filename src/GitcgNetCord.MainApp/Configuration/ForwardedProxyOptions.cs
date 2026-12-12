using System.ComponentModel.DataAnnotations;
using System.Net;

namespace GitcgNetCord.MainApp.Configuration;

/// <summary>
/// Configuration options for trusted reverse proxies and forwarded HTTP headers.
/// </summary>
public sealed class ForwardedProxyOptions : IValidatableObject
{
    public const string ConfigurationSectionName = "ForwardedHeaders";

    internal static readonly IPNetwork[] DefaultPrivateNetworks =
    [
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("fc00::/7")
    ];

    /// <summary>
    /// Gets or sets whether private/Docker RFC 1918 and IPv6 ULA subnets are trusted by default.
    /// Set to <see langword="false"/> for strict allowlist mode using only loopback defaults plus
    /// <see cref="KnownIPNetworks"/> and <see cref="KnownProxies"/>.
    /// </summary>
    public bool TrustPrivateNetworks { get; set; } = true;

    /// <summary>
    /// Gets or sets explicit trusted proxy CIDR ranges (for example, <c>172.18.0.0/16</c>).
    /// </summary>
    public List<string> KnownIPNetworks { get; set; } = [];

    /// <summary>
    /// Gets or sets explicit trusted proxy IP addresses (for example, <c>172.18.0.2</c>).
    /// </summary>
    public List<string> KnownProxies { get; set; } = [];

    /// <summary>
    /// Gets or sets the maximum number of proxy hops processed from <c>X-Forwarded-For</c>.
    /// </summary>
    [Range(1, int.MaxValue)]
    public int ForwardLimit { get; set; } = 1;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (KnownIPNetworks is not null)
        {
            for (var i = 0; i < KnownIPNetworks.Count; i++)
            {
                var entry = KnownIPNetworks[i];
                if (string.IsNullOrWhiteSpace(entry) || !IPNetwork.TryParse(entry.Trim(), out _))
                {
                    yield return new ValidationResult(
                        $"ForwardedHeaders:KnownIPNetworks[{i}] ('{entry}') must be a valid CIDR network (for example, '172.18.0.0/16').",
                        [nameof(KnownIPNetworks)]
                    );
                }
            }
        }

        if (KnownProxies is not null)
        {
            for (var i = 0; i < KnownProxies.Count; i++)
            {
                var entry = KnownProxies[i];
                if (string.IsNullOrWhiteSpace(entry) || !IPAddress.TryParse(entry.Trim(), out _))
                {
                    yield return new ValidationResult(
                        $"ForwardedHeaders:KnownProxies[{i}] ('{entry}') must be a valid IP address (for example, '172.18.0.2').",
                        [nameof(KnownProxies)]
                    );
                }
            }
        }
    }
}
