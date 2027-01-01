using GitcgEngine.Cards;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.MatchRecorder;

public sealed class MatchRecorderFeatureFlagTests
{
    [Fact]
    public void AddMatchRecorderServices_WhenDisabled_DoesNotRegisterRecorderServices()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MatchRecorder:Enabled"] = "false"
            })
            .Build();

        services.AddMatchRecorderServices(config);

        Assert.DoesNotContain(services, d => d.ServiceType == typeof(MatchRecordService));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(CardDefinitionRegistry));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(MatchRecorderOperatorAuthService));
    }

    [Fact]
    public void AddMatchRecorderServices_WhenEnabled_RegistersRecorderServices()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MatchRecorder:Enabled"] = "true"
            })
            .Build();

        services.AddMatchRecorderServices(config);

        Assert.Contains(services, d => d.ServiceType == typeof(MatchRecordService));
        Assert.Contains(services, d => d.ServiceType == typeof(CardDefinitionRegistry));
        Assert.Contains(services, d => d.ServiceType == typeof(MatchRecorderOperatorAuthService));
        Assert.Contains(services, d => d.ServiceType == typeof(MatchDeckImportService));
        Assert.Contains(services, d => d.ServiceType == typeof(MatchRecorderLocalization));
        Assert.Contains(services, d => d.ServiceType == typeof(MatchDraftState));
    }
}
