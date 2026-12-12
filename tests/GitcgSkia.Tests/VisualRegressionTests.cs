using GitcgSkia.Extensions;
using GitcgSkia.Preview;
using GitcgSkia.Preview.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace GitcgSkia.Tests;

public class VisualRegressionTests
{
    public static TheoryData<string> ScenarioNames()
    {
        var data = new TheoryData<string>();
        foreach (var scenario in PreviewRunner.BuildOfflineScenarios())
        {
            data.Add(Path.GetFileNameWithoutExtension(scenario.FileName));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ScenarioNames))]
    public async Task OfflineScenario_MatchesGoldenBaseline(string scenarioName)
    {
        var scenario = PreviewRunner.BuildOfflineScenarios()
            .Single(s => string.Equals(
                Path.GetFileNameWithoutExtension(s.FileName),
                scenarioName,
                StringComparison.Ordinal));

        using var handler = new SyntheticIconHttpMessageHandler();
        using var httpClient = new HttpClient(handler);

        var services = new ServiceCollection();
        services.AddHybridCache();
        services.AddSingleton(httpClient);
        services.AddGitcgSkia();

        await using var provider = services.BuildServiceProvider();
        await using var stream = await scenario.RenderAsync(provider);

        await VisualRegressionAssert.AssertMatchesGoldenAsync(scenarioName, stream);
    }
}
