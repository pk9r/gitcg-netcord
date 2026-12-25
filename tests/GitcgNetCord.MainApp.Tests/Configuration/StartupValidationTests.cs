using GitcgNetCord.Core.Configuration;
using GitcgNetCord.MainApp.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.Configuration;

public class StartupValidationTests
{
    [Fact]
    public void ValidateDiscordConfiguration_WhenConfigurationNull_ThrowsArgumentNullException()
    {
        IConfiguration configuration = null!;

        Assert.Throws<ArgumentNullException>(() => configuration.ValidateDiscordConfiguration());
    }

    [Fact]
    public void ValidateDiscordConfiguration_WhenTokenMissing_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() => config.ValidateDiscordConfiguration());
        Assert.Contains("Discord bot token is missing", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void ValidateDiscordConfiguration_WhenTokenWhitespace_ThrowsInvalidOperationException(string whitespaceToken)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Discord:Token"] = whitespaceToken
            })
            .Build();

        var ex = Assert.Throws<InvalidOperationException>(() => config.ValidateDiscordConfiguration());
        Assert.Contains("Discord bot token is missing", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateDiscordConfiguration_WhenDiscordTokenProvided_DoesNotThrow()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Discord:Token"] = "valid.bot.token"
            })
            .Build();

        var exception = Record.Exception(() => config.ValidateDiscordConfiguration());
        Assert.Null(exception);
    }

    [Fact]
    public void ValidateDiscordConfiguration_WhenFallbackTokenProvided_DoesNotThrow()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Token"] = "valid.fallback.token"
            })
            .Build();

        var exception = Record.Exception(() => config.ValidateDiscordConfiguration());
        Assert.Null(exception);
    }

    [Fact]
    public void MatchTrackingOptions_DefaultValuesPassStartupValidation()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddOptionsWithValidateOnStart<MatchTrackingOptions>()
            .BindConfiguration(MatchTrackingOptions.ConfigurationSectionName)
            .ValidateDataAnnotations();

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<MatchTrackingOptions>>().Value;

        Assert.Equal(5, options.PollingIntervalMinutes);
        Assert.Equal(1500, options.AccountThrottleMs);
        Assert.Equal(["Matching Mode", "Arena of Champions", "Teammate Invitation"], options.WhitelistedMatchTypes);
    }

    [Fact]
    public void MatchTrackingOptions_InvalidPollingInterval_FailsValidation()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MatchTracking:PollingIntervalMinutes"] = "0"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddOptionsWithValidateOnStart<MatchTrackingOptions>()
            .BindConfiguration(MatchTrackingOptions.ConfigurationSectionName)
            .ValidateDataAnnotations();

        using var provider = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<MatchTrackingOptions>>().Value);
    }

    [Fact]
    public void ValidateDiscordConfiguration_WhenHeadlessOptInInDevelopment_DoesNotThrow()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [StartupValidationExtensions.AllowHeadlessInDevelopmentKey] = "true"
            })
            .Build();
        var env = new TestHostEnvironment(Environments.Development);

        var exception = Record.Exception(() => config.ValidateDiscordConfiguration(env));

        Assert.Null(exception);
        Assert.True(config.ShouldRunHeadless(env));
    }

    [Theory]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void ValidateDiscordConfiguration_WhenHeadlessOptInOutsideDevelopment_ThrowsInvalidOperationException(string environmentName)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [StartupValidationExtensions.AllowHeadlessInDevelopmentKey] = "true"
            })
            .Build();
        var env = new TestHostEnvironment(environmentName);

        var ex = Assert.Throws<InvalidOperationException>(() => config.ValidateDiscordConfiguration(env));
        Assert.Contains("Discord bot token is missing", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(config.ShouldRunHeadless(env));
    }

    [Fact]
    public void ValidateDiscordConfiguration_InDevelopmentWithoutOptIn_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();
        var env = new TestHostEnvironment(Environments.Development);

        Assert.Throws<InvalidOperationException>(() => config.ValidateDiscordConfiguration(env));
        Assert.False(config.ShouldRunHeadless(env));
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "GitcgNetCord.MainApp.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
