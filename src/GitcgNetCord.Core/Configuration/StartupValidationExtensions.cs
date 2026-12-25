using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace GitcgNetCord.Core.Configuration;

/// <summary>
/// Extension methods for early startup and bootstrapping validation.
/// </summary>
public static class StartupValidationExtensions
{
    public const string AllowHeadlessInDevelopmentKey = "Discord:AllowHeadlessInDevelopment";

    /// <summary>
    /// Validates that the Discord bot token is configured.
    /// Throws an <see cref="InvalidOperationException"/> if the token is missing or empty.
    /// </summary>
    public static void ValidateDiscordConfiguration(this IConfiguration configuration)
        => ValidateDiscordConfiguration(configuration, environment: null);

    /// <summary>
    /// Validates that the Discord bot token is configured, allowing explicit opt-in headless mode
    /// exclusively when running in <c>Development</c>.
    /// </summary>
    public static void ValidateDiscordConfiguration(this IConfiguration configuration, IHostEnvironment? environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var token = GetDiscordToken(configuration);
        if (!string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        if (configuration.IsHeadlessDevelopmentOptIn(environment))
        {
            return;
        }

        throw new InvalidOperationException(
            "Discord bot token is missing or empty. Please configure 'Discord:Token' (or 'Token') via environment variables, user secrets (dotnet user-secrets set \"Discord:Token\" \"<token>\"), appsettings.json, or Azure Key Vault before starting the application."
        );
    }

    /// <summary>
    /// Returns <see langword="true"/> only when running in <c>Development</c> with
    /// <c>Discord:AllowHeadlessInDevelopment</c> set to <see langword="true"/> and no Discord bot token configured.
    /// </summary>
    public static bool ShouldRunHeadless(this IConfiguration configuration, IHostEnvironment? environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return string.IsNullOrWhiteSpace(GetDiscordToken(configuration))
            && configuration.IsHeadlessDevelopmentOptIn(environment);
    }

    private static bool IsHeadlessDevelopmentOptIn(this IConfiguration configuration, IHostEnvironment? environment)
        => environment is not null
            && environment.IsDevelopment()
            && configuration.GetValue<bool>(AllowHeadlessInDevelopmentKey);

    private static string? GetDiscordToken(IConfiguration configuration)
        => configuration["Discord:Token"] ?? configuration["Token"];

    /// <summary>
    /// Removes workstation user-secrets JSON sources for deterministic in-memory test host isolation.
    /// </summary>
    public static IConfigurationBuilder RemoveUserSecretsSources(this IConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        var sources = configurationBuilder.Sources;
        for (var i = sources.Count - 1; i >= 0; i--)
        {
            var path = sources[i].GetType().GetProperty("Path")?.GetValue(sources[i]) as string;
            if (path is not null && path.EndsWith("secrets.json", StringComparison.OrdinalIgnoreCase))
            {
                sources.RemoveAt(i);
            }
        }

        return configurationBuilder;
    }
}
