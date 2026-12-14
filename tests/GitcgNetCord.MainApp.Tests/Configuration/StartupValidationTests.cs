using System.Net;
using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.InternalApi;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MatchTracker;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NetCord.Gateway;
using NetCord.Rest;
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

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "GitcgNetCord.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Theory]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void ValidateDiscordConfiguration_WithEnvironment_WhenTokenMissingInNonDevelopment_ThrowsEvenIfHeadlessEnabled(string environmentName)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Discord:Token"] = "",
                ["Discord:AllowHeadlessInDevelopment"] = "true"
            })
            .Build();
        var env = new StubHostEnvironment(environmentName);

        Assert.False(config.IsHeadlessDevelopmentMode(env));
        var ex = Assert.Throws<InvalidOperationException>(() => config.ValidateDiscordConfiguration(env));
        Assert.Contains("Discord bot token is missing", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateDiscordConfiguration_WithEnvironment_WhenTokenMissingInDevelopmentAndHeadlessFalse_Throws()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Discord:Token"] = "",
                ["Discord:AllowHeadlessInDevelopment"] = "false"
            })
            .Build();
        var env = new StubHostEnvironment(Environments.Development);

        Assert.False(config.IsHeadlessDevelopmentMode(env));
        Assert.Throws<InvalidOperationException>(() => config.ValidateDiscordConfiguration(env));
    }

    [Fact]
    public void ValidateDiscordConfiguration_WithEnvironment_WhenHeadlessInDevelopmentEnabledAndTokenMissing_Succeeds()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Discord:Token"] = "",
                ["Discord:AllowHeadlessInDevelopment"] = "true"
            })
            .Build();
        var env = new StubHostEnvironment(Environments.Development);

        Assert.True(config.IsHeadlessDevelopmentMode(env));
        var exception = Record.Exception(() => config.ValidateDiscordConfiguration(env));
        Assert.Null(exception);
    }

    [Fact]
    public void IsHeadlessDevelopmentMode_WhenTokenProvidedInDevelopment_ReturnsFalse()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Discord:Token"] = "valid.bot.token",
                ["Discord:AllowHeadlessInDevelopment"] = "true"
            })
            .Build();
        var env = new StubHostEnvironment(Environments.Development);

        Assert.False(config.IsHeadlessDevelopmentMode(env));
        var exception = Record.Exception(() => config.ValidateDiscordConfiguration(env));
        Assert.Null(exception);
    }

    [Fact]
    public async Task Hosts_InHeadlessDevelopmentMode_BuildAndServeHealthyWithoutDiscordGatewayOrRest()
    {
        var mainApp = MainAppHost.Build(
            ["--environment", Environments.Development],
            builder =>
            {
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Discord:Token"] = "",
                    ["Token"] = "",
                    ["Discord:AllowHeadlessInDevelopment"] = "true"
                });
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"MainHeadless_{Guid.NewGuid()}"));
            },
            useExternalBackingServices: false
        );

        await using var _ = mainApp;
        Assert.Null(mainApp.Services.GetService<GatewayClient>());
        Assert.Null(mainApp.Services.GetService<RestClient>());

        await mainApp.StartAsync();
        try
        {
            var baseAddress = new Uri(
                mainApp.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()
            );
            using var client = new HttpClient { BaseAddress = baseAddress };
            var health = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        }
        finally
        {
            await mainApp.StopAsync();
        }

        using var trackerApp = MatchTrackerHost.Build(
            ["--environment", Environments.Development],
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Discord:Token"] = "",
                    ["Token"] = "",
                    ["Discord:AllowHeadlessInDevelopment"] = "true"
                });
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"TrackerHeadless_{Guid.NewGuid()}"));
            },
            useExternalBackingServices: false
        );
        Assert.Null(trackerApp.Services.GetService<RestClient>());
        Assert.DoesNotContain(trackerApp.Services.GetServices<IHostedService>(), s => s is MatchTrackingWorker);

        using var internalApiApp = InternalApiHost.Build(
            ["--environment", Environments.Development],
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Discord:Token"] = "",
                    ["Token"] = "",
                    ["Discord:AllowHeadlessInDevelopment"] = "true"
                });
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"ApiHeadless_{Guid.NewGuid()}"));
            },
            useExternalBackingServices: false
        );
        Assert.Null(internalApiApp.Services.GetService<RestClient>());
    }
}
