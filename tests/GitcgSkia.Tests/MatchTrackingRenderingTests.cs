using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using GitcgSkia.Extensions;
using GitcgSkia.Preview.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace GitcgSkia.Tests;

public class MatchTrackingRenderingTests
{
    private static IServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddHybridCache();
        services.AddSingleton(new HttpClient(new SyntheticIconHttpMessageHandler()));
        services.AddGitcgSkia();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task MatchCardImageCreator_ValidMatch_ProducesDecodablePng()
    {
        var sp = CreateServices();
        var creator = sp.GetRequiredService<IMatchCardImageCreator>();
        var data = MatchTrackingRenderFixtures.CreateVictoryMatchCard();

        await using var stream = await creator.CreateImageAsync(data);

        Assert.True(stream.Length > 0);
        Assert.Equal(0, stream.Position);

        using var bitmap = SKBitmap.Decode(stream);
        Assert.NotNull(bitmap);
        Assert.Equal(1100, bitmap.Width);
        Assert.Equal(350, bitmap.Height);
    }

    [Fact]
    public async Task MatchCardImageCreator_FailingIconsAndPartialLineup_StillProducesValidPng()
    {
        var sp = CreateServices();
        var creator = sp.GetRequiredService<IMatchCardImageCreator>();
        var data = MatchTrackingRenderFixtures.CreateDefeatEdgeMatchCard();

        await using var stream = await creator.CreateImageAsync(data);

        Assert.True(stream.Length > 0);
        Assert.Equal(0, stream.Position);

        using var bitmap = SKBitmap.Decode(stream);
        Assert.NotNull(bitmap);
        Assert.Equal(1100, bitmap.Width);
        Assert.Equal(350, bitmap.Height);
    }

    [Fact]
    public async Task MatchStatsOverviewImageCreator_StandardStats_ProducesDecodablePng()
    {
        var sp = CreateServices();
        var creator = sp.GetRequiredService<IMatchStatsOverviewImageCreator>();
        var data = MatchTrackingRenderFixtures.CreateStandardOverview();

        await using var stream = await creator.CreateImageAsync(data);

        Assert.True(stream.Length > 0);
        Assert.Equal(0, stream.Position);

        using var bitmap = SKBitmap.Decode(stream);
        Assert.NotNull(bitmap);
        Assert.Equal(1200, bitmap.Width);
        Assert.True(bitmap.Height > 500);
    }

    [Fact]
    public async Task MatchStatsOverviewImageCreator_EmptyModesAndFailingIcons_StillProducesValidPng()
    {
        var sp = CreateServices();
        var creator = sp.GetRequiredService<IMatchStatsOverviewImageCreator>();
        var data = MatchTrackingRenderFixtures.CreateEdgeOverview();

        await using var stream = await creator.CreateImageAsync(data);

        Assert.True(stream.Length > 0);
        Assert.Equal(0, stream.Position);

        using var bitmap = SKBitmap.Decode(stream);
        Assert.NotNull(bitmap);
        Assert.Equal(1200, bitmap.Width);
        Assert.True(bitmap.Height > 450);
    }
}
