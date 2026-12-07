using System.Net;
using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;
using GitcgSkia.Extensions;
using GitcgSkia.ImageCreators.CardStats.Charts;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace GitcgSkia.Tests;

public class ChartsCardStatsRenderingTests
{
    private sealed class FakeIconHandler : HttpMessageHandler
    {
        private readonly byte[] _pngBytes;

        public FakeIconHandler()
        {
            using var bmp = new SKBitmap(48, 48);
            using var canvas = new SKCanvas(bmp);
            canvas.Clear(SKColors.DeepSkyBlue);
            using var data = bmp.Encode(SKEncodedImageFormat.Png, 100);
            _pngBytes = data.ToArray();
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri?.AbsoluteUri.Contains("fail", StringComparison.OrdinalIgnoreCase) == true)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(_pngBytes)
            });
        }
    }

    private static IServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddHybridCache();
        services.AddSingleton(new HttpClient(new FakeIconHandler()));
        services.AddGitcgSkia();
        return services.BuildServiceProvider();
    }

    private static CardStatsRenderData CreateData(
        IReadOnlyList<SnapshotTrendPoint> trend,
        bool overlappingPoints = false,
        bool includeFailingIcon = false
    )
    {
        var chars = overlappingPoints
            ? new List<CardStatRenderItem>
            {
                new(1101, "Char A", "CardTypeCharacter", "https://example.com/a.png", 20, 14, 0.70f),
                new(1102, "Char B", "CardTypeCharacter", "https://example.com/b.png", 20, 14, 0.70f),
                new(1103, "Char C", "CardTypeCharacter", "https://example.com/c.png", 20, 14, 0.70f),
                new(1104, "Char D", "CardTypeCharacter", includeFailingIcon ? "https://example.com/fail.png" : "https://example.com/d.png", 5, 1, 0.20f)
            }
            : new List<CardStatRenderItem>
            {
                new(1101, "Furina", "CardTypeCharacter", includeFailingIcon ? "https://example.com/fail.png" : "https://example.com/furina.png", 35, 28, 0.80f),
                new(1102, "Nahida", "CardTypeCharacter", "https://example.com/nahida.png", 12, 9, 0.75f),
                new(1103, "Zhongli", "CardTypeCharacter", "https://example.com/zhongli.png", 30, 12, 0.40f),
                new(1104, "Albedo", "CardTypeCharacter", "", 6, 2, 0.33f)
            };

        return new CardStatsRenderData(
            Nickname: "Traveler",
            Uid: "800000001",
            PeriodDescription: "From 5.6 to Present",
            TotalGames: 100,
            TotalWins: 62,
            OverallWinRate: 0.62f,
            MinUseCountThreshold: 1,
            IsPercentThreshold: true,
            MinUseCountInput: "1%",
            BestWinRateCharacters: chars,
            LowestWinRateCharacters: chars,
            TopUseCharacters: chars,
            TopUseActions: [],
            UsedCharacters: chars,
            SnapshotTrend: trend
        );
    }

    [Fact]
    public async Task CreateImageAsync_WithMultipleSnapshotPoints_RendersValidAnalyticsPng()
    {
        var sp = CreateServices();
        var creator = sp.GetRequiredService<ChartsCardStatsImageCreator>();
        var baseDate = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var trend = new List<SnapshotTrendPoint>
        {
            new("12-01", baseDate, 20, 10, 0.50f),
            new("12-02", baseDate.AddDays(1), 45, 27, 0.60f),
            new("12-03", baseDate.AddDays(2), 70, 46, 46f / 70f),
            new("Present", baseDate.AddDays(3), 100, 62, 0.62f)
        };

        await using var stream = await creator.CreateImageAsync(CreateData(trend));

        Assert.NotNull(stream);
        Assert.True(stream.Length > 0);
        using var bitmap = SKBitmap.Decode(stream);
        Assert.NotNull(bitmap);
        Assert.Equal(1200, bitmap.Width);
        Assert.Equal(980, bitmap.Height);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task CreateImageAsync_FewerThanTwoSnapshotPoints_RendersFallbackWithoutThrowing(int count)
    {
        var sp = CreateServices();
        var creator = sp.GetRequiredService<ChartsCardStatsImageCreator>();
        var trend = count == 0
            ? new List<SnapshotTrendPoint>()
            : [new SnapshotTrendPoint("Present", DateTimeOffset.UtcNow, 100, 62, 0.62f)];

        await using var stream = await creator.CreateImageAsync(CreateData(trend));

        using var bitmap = SKBitmap.Decode(stream);
        Assert.NotNull(bitmap);
        Assert.Equal(1200, bitmap.Width);
        Assert.Equal(980, bitmap.Height);
    }

    [Fact]
    public async Task CreateImageAsync_OverlappingScatterPointsAndFailingIcons_ResolvesCleanly()
    {
        var sp = CreateServices();
        var creator = sp.GetRequiredService<ChartsCardStatsImageCreator>();
        var data = CreateData(trend: [], overlappingPoints: true, includeFailingIcon: true);

        await using var stream = await creator.CreateImageAsync(data);

        using var bitmap = SKBitmap.Decode(stream);
        Assert.NotNull(bitmap);
        Assert.Equal(1200, bitmap.Width);
        Assert.Equal(980, bitmap.Height);
    }

    [Fact]
    public void ComputeTrendYAxisRange_NarrowWinRateSpread_AutoScalesWithMinimumSpan()
    {
        var baseDate = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var points = new List<SnapshotTrendPoint>
        {
            new("12-01", baseDate, 10, 6, 0.61f),
            new("12-02", baseDate.AddDays(1), 10, 6, 0.62f),
            new("12-03", baseDate.AddDays(2), 10, 6, 0.63f)
        };

        var (minRate, maxRate) = ChartsCardStatsImageCreator.ComputeTrendYAxisRange(points, overallWinRate: 0.62f);

        Assert.InRange(minRate, 0.55f, 0.57f);
        Assert.InRange(maxRate, 0.67f, 0.69f);
        Assert.True(maxRate - minRate >= 0.10f);
    }

    [Fact]
    public void ComputeTrendYAxisRange_ExtremeValues_ClampsWithinZeroToOne()
    {
        var baseDate = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var points = new List<SnapshotTrendPoint>
        {
            new("12-01", baseDate, 5, 0, 0.00f),
            new("12-02", baseDate.AddDays(1), 5, 5, 1.00f)
        };

        var (minRate, maxRate) = ChartsCardStatsImageCreator.ComputeTrendYAxisRange(points, overallWinRate: 0.50f);

        Assert.Equal(0f, minRate);
        Assert.Equal(1f, maxRate);
    }

    [Fact]
    public void ResolveCollision_OverlappingOrigin_ClustersTightlyWithinPlotBounds()
    {
        var bounds = new SKRect(0f, 0f, 500f, 300f);
        var origin = new SKPoint(250f, 150f);
        var placed = new List<SKPoint>();
        const float minSeparation = 28f;

        for (var i = 0; i < 6; i++)
        {
            var point = ChartsCardStatsImageCreator.ResolveCollision(
                origin,
                bounds,
                margin: 21f,
                minSeparation,
                placed
            );
            placed.Add(point);
        }

        Assert.Equal(origin, placed[0]);
        for (var i = 1; i < placed.Count; i++)
        {
            Assert.True(SKPoint.Distance(origin, placed[i]) <= minSeparation * 1.85f);
            for (var j = 0; j < i; j++)
            {
                Assert.True(SKPoint.Distance(placed[i], placed[j]) >= minSeparation - 0.1f);
            }
        }
    }
}
