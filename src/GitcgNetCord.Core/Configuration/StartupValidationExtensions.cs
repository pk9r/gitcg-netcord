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
    /// Returns true only when running in <c>Development</c> with
    /// <c>Discord:AllowHeadlessInDevelopment=true</c> and no Discord bot token configured.
    /// </summary>
    public static bool IsHeadlessDevelopmentMode(
        this IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (!environment.IsDevelopment())
        {
            return false;
        }

        if (!configuration.GetValue<bool>(AllowHeadlessInDevelopmentKey))
        {
            return false;
        }

        var token = configuration["Discord:Token"] ?? configuration["Token"];
        return string.IsNullOrWhiteSpace(token);
    }

    /// <summary>
    /// Validates that the Discord bot token is configured.
    /// Throws an <see cref="InvalidOperationException"/> if the token is missing or empty.
    /// </summary>
    public static void ValidateDiscordConfiguration(this IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var token = configuration["Discord:Token"] ?? configuration["Token"];
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException(
                "Discord bot token is missing or empty. Please configure 'Discord:Token' (or 'Token') via environment variables, user secrets (dotnet user-secrets set \"Discord:Token\" \"<token>\"), appsettings.json, or Azure Key Vault before starting the application."
            );
        }
    }

    /// <summary>
    /// Validates that the Discord bot token is configured unless running in explicit
    /// headless <c>Development</c> mode (<see cref="IsHeadlessDevelopmentMode"/>).
    /// </summary>
    public static void ValidateDiscordConfiguration(
        this IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        if (configuration.IsHeadlessDevelopmentMode(environment))
        {
            return;
        }

        configuration.ValidateDiscordConfiguration();
    }
}
