using System.Globalization;
using System.Net;
using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;
using GitcgSkia.Extensions;
using GitcgSkia.ImageCreators.CardStats.Dashboard;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace GitcgSkia.Tests;

public class DashboardCardStatsRenderingTests
{
    private sealed class SelectiveFakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly byte[] _pngBytes;

        public SelectiveFakeHttpMessageHandler()
        {
            using var bmp = new SKBitmap(64, 64);
            using var canvas = new SKCanvas(bmp);
            canvas.Clear(SKColors.MediumPurple);
            using var data = bmp.Encode(SKEncodedImageFormat.Png, 100);
            _pngBytes = data.ToArray();
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri?.AbsoluteUri.Contains("broken", StringComparison.OrdinalIgnoreCase) == true)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            if (request.RequestUri?.AbsoluteUri.Contains("corrupt", StringComparison.OrdinalIgnoreCase) == true)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent([1, 2, 3, 4])
                });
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
        services.AddSingleton(new HttpClient(new SelectiveFakeHttpMessageHandler()));
        services.AddGitcgSkia();
        return services.BuildServiceProvider();
    }

    private static CardStatsRenderData CreateSampleRenderData(
        bool emptyWinRates = false,
        bool includeFailingIcons = false
    )
    {
        var chars = new List<CardStatRenderItem>
        {
            new(1101, "Furina", "CardTypeCharacter", includeFailingIcons ? "https://example.com/broken.png" : "https://example.com/furina.png", 28, 22, 22f / 28f),
            new(1102, "Nahida", "CardTypeCharacter", includeFailingIcons ? "https://example.com/corrupt.png" : "https://example.com/nahida.png", 20, 14, 0.70f),
            new(1103, "Zhongli", "CardTypeCharacter", includeFailingIcons ? "" : "https://example.com/zhongli.png", 15, 6, 0.40f),
            new(1104, "Keqing With A Very Long Character Name To Test Truncation", "CardTypeCharacter", "https://example.com/keqing.png", 10, 3, 0.30f)
        };

        var actions = new List<CardStatRenderItem>
        {
            new(311001, "The Bestest Travel Companion!", "CardTypeEvent", "https://example.com/action1.png", 90, 0, 0f),
            new(311002, "Changing Shifts", "CardTypeEvent", includeFailingIcons ? "https://example.com/broken_action.png" : "https://example.com/action2.png", 76, 0, 0f)
        };

        return new CardStatsRenderData(
            Nickname: "Traveler",
            Uid: "800000001",
            PeriodDescription: "Version 4.7 (4.7 to Present)",
            TotalGames: 120,
            TotalWins: 78,
            OverallWinRate: 78f / 120f,
            MinUseCountThreshold: 1,
            IsPercentThreshold: true,
            MinUseCountInput: "1%",
            BestWinRateCharacters: emptyWinRates ? [] : chars.OrderByDescending(c => c.WinRate).ToList(),
            LowestWinRateCharacters: emptyWinRates ? [] : chars.OrderBy(c => c.WinRate).ToList(),
            TopUseCharacters: chars,
            TopUseActions: actions,
            UsedCharacters: chars,
            SnapshotTrend: []
        );
    }

    [Fact]
    public async Task CreateImageAsync_ValidStats_ProducesDecodablePng()
    {
        var sp = CreateServices();
        var creator = sp.GetRequiredService<DashboardCardStatsImageCreator>();
        var data = CreateSampleRenderData();

        await using var stream = await creator.CreateImageAsync(data);

        Assert.NotNull(stream);
        Assert.True(stream.Length > 0);
        Assert.Equal(0, stream.Position);

        using var bitmap = SKBitmap.Decode(stream);
        Assert.NotNull(bitmap);
        Assert.Equal(1200, bitmap.Width);
        Assert.True(bitmap.Height > 450);
    }

    [Fact]
    public async Task CreateImageAsync_EmptyWinRateFilters_StillRendersValidPng()
    {
        var sp = CreateServices();
        var creator = sp.GetRequiredService<DashboardCardStatsImageCreator>();
        var data = CreateSampleRenderData(emptyWinRates: true);

        await using var stream = await creator.CreateImageAsync(data);

        using var bitmap = SKBitmap.Decode(stream);
        Assert.NotNull(bitmap);
        Assert.Equal(1200, bitmap.Width);
        Assert.True(bitmap.Height > 350);
    }

    [Fact]
    public void ActionCardArtSize_PreservesPortraitRectangularAspectRatio()
    {
        var charSize = DashboardCardStatsImageCreator.CharacterIconSize;
        var actionSize = DashboardCardStatsImageCreator.ActionCardArtSize;

        Assert.Equal(charSize.Width, charSize.Height);
        Assert.True(actionSize.Height > actionSize.Width);
        Assert.InRange(actionSize.Width / actionSize.Height, 0.55f, 0.62f);
    }

    [Fact]
    public void ComputeCoverSourceRect_PreservesAspectRatioWithoutStretching()
    {
        // Portrait 300x514 into square 52x52 -> crops height to 300x300
        var squareCrop = GitcgSkia.ImageCreators.CardStats.CardStatsSkiaHelpers.ComputeCoverSourceRect(300, 514, 52f, 52f);
        Assert.Equal(300f, squareCrop.Width, precision: 2);
        Assert.Equal(300f, squareCrop.Height, precision: 2);

        // Portrait 300x514 into portrait 38x64 -> preserves nearly full card height
        var portraitCrop = GitcgSkia.ImageCreators.CardStats.CardStatsSkiaHelpers.ComputeCoverSourceRect(300, 514, 38f, 64f);
        Assert.Equal(300f, portraitCrop.Width, precision: 2);
        Assert.InRange(portraitCrop.Height, 505f, 514f);
    }

    [Fact]
    public async Task CreateImageAsync_MissingOrBrokenIcons_RendersPlaceholderWithoutThrowing()
    {
        var sp = CreateServices();
        var creator = sp.GetRequiredService<DashboardCardStatsImageCreator>();
        var data = CreateSampleRenderData(includeFailingIcons: true);

        await using var stream = await creator.CreateImageAsync(data);

        using var bitmap = SKBitmap.Decode(stream);
        Assert.NotNull(bitmap);
        Assert.True(bitmap.Width > 0 && bitmap.Height > 0);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("vi-VN")]
    public async Task CreateImageAsync_AcrossCultures_UsesCultureInvariantPercentFormatting(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);

            Assert.Equal("65.00%", GitcgSkia.ImageCreators.CardStats.CardStatsSkiaHelpers.FormatWinRate(0.65f));

            var sp = CreateServices();
            var creator = sp.GetRequiredService<DashboardCardStatsImageCreator>();
            await using var stream = await creator.CreateImageAsync(CreateSampleRenderData());
            using var bitmap = SKBitmap.Decode(stream);
            Assert.NotNull(bitmap);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
}
