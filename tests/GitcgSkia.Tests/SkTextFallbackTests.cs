using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;
using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using GitcgSkia.Extensions;
using GitcgSkia.ImageCreators.CardStats;
using GitcgSkia.ImageCreators.CardStats.Charts;
using GitcgSkia.ImageCreators.CardStats.Dashboard;
using GitcgSkia.ImageCreators.Deck.GameBackground;
using GitcgSkia.ImageCreators.MatchTracking;
using GitcgSkia.Preview.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace GitcgSkia.Tests;

public class SkTextFallbackTests
{
    private static ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddHybridCache();
        services.AddSingleton(new HttpClient(new SyntheticIconHttpMessageHandler()));
        services.AddGitcgSkia();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task HasUnsupportedGlyphs_DistinguishesLatinFromJapanese()
    {
        using var roboto = await SkAssetsUtils.LoadRobotoRegularFontAsync();
        using var font = CardStatsSkiaHelpers.CreateCrispFont(roboto, 16f);

        Assert.False(SkTextFallback.HasUnsupportedGlyphs("Traveler | UID 800000001", font));
        Assert.True(SkTextFallback.HasUnsupportedGlyphs("旅人", font));
        Assert.True(SkTextFallback.HasUnsupportedGlyphs("フリーナ", font));
        Assert.True(SkTextFallback.HasUnsupportedGlyphs("ひらがな", font));
        Assert.True(SkTextFallback.HasUnsupportedGlyphs("Traveler 蛍", font));
    }

    [Fact]
    public async Task MeasureAndTruncate_AccuratelyMeasuresMixedLatinAndCjkStrings()
    {
        using var roboto = await SkAssetsUtils.LoadRobotoBoldFontAsync();
        using var font = CardStatsSkiaHelpers.CreateCrispFont(roboto, 18f);
        using var fallbackFonts = await SkFallbackFontSet.LoadAsync();

        const string sample = "Traveler・神里綾華・フリーナ・テスト文字列";
        var fullWidth = SkTextFallback.MeasureText(sample, font, fallbackFonts);
        Assert.True(fullWidth > 200f);

        var truncated = CardStatsSkiaHelpers.TruncateText(sample, font, 160f, fallbackFonts);
        Assert.EndsWith("...", truncated, StringComparison.Ordinal);
        Assert.NotEqual("...", truncated);
        Assert.True(SkTextFallback.MeasureText(truncated, font, fallbackFonts) <= 160.5f);
    }

    [Fact]
    public async Task DrawText_RendersJapaneseGlyphsDifferentlyFromRawMissingGlyphFallback()
    {
        using var roboto = await SkAssetsUtils.LoadRobotoRegularFontAsync();
        using var font = CardStatsSkiaHelpers.CreateCrispFont(roboto, 24f);
        using var fallbackFonts = await SkFallbackFontSet.LoadAsync();
        using var paint = new SKPaint { IsAntialias = true, Color = SKColors.White };

        const string jpText = "神里綾華・クレー・ひらがな";

        using var fallbackBmp = new SKBitmap(420, 64);
        using (var canvas = new SKCanvas(fallbackBmp))
        {
            canvas.Clear(SKColors.Black);
            SkTextFallback.DrawText(canvas, jpText, new SKPoint(12f, 40f), SKTextAlign.Left, font, paint, fallbackFonts);
        }

        using var rawBmp = new SKBitmap(420, 64);
        using (var rawCanvas = new SKCanvas(rawBmp))
        {
            rawCanvas.Clear(SKColors.Black);
            rawCanvas.DrawText(jpText, 12f, 40f, SKTextAlign.Left, font, paint);
        }

        // Verify distinct glyph shapes rendered (not repeated identical tofu boxes).
        var diffPixels = 0;
        for (var y = 0; y < fallbackBmp.Height; y++)
        {
            for (var x = 0; x < fallbackBmp.Width; x++)
            {
                if (fallbackBmp.GetPixel(x, y) != rawBmp.GetPixel(x, y))
                {
                    diffPixels++;
                }
            }
        }

        Assert.True(diffPixels > 100, $"Expected fallback Japanese glyphs to differ from raw tofu rendering, got {diffPixels} differing pixels.");
    }

    [Fact]
    public async Task AllImageCreators_HandleJapaneseAndMixedCjkInputsCleanly()
    {
        await using var sp = CreateServices();

        var matchCreator = sp.GetRequiredService<IMatchCardImageCreator>();
        await using (var s = await matchCreator.CreateImageAsync(MatchTrackingRenderFixtures.CreateCjkMatchCard()))
        {
            using var bmp = SKBitmap.Decode(s);
            Assert.NotNull(bmp);
            Assert.Equal(1100, bmp.Width);
        }

        var overviewCreator = sp.GetRequiredService<IMatchStatsOverviewImageCreator>();
        var baseOverview = MatchTrackingRenderFixtures.CreateStandardOverview();
        var cjkOverview = baseOverview with
        {
            ScopeText = "過去30日間 • モード: マッチング対戦",
            ModeStats = [new("マッチング対戦", 10, 7, 0.7f)],
            TopLineups =
            [
                new(
                    [
                        new(1211, "フリーナ", ""),
                        new(1303, "ベネット", ""),
                        new(1703, "ナヒーダ", "")
                    ],
                    10,
                    7,
                    0.7f
                )
            ]
        };
        await using (var s = await overviewCreator.CreateImageAsync(cjkOverview))
        {
            using var bmp = SKBitmap.Decode(s);
            Assert.NotNull(bmp);
            Assert.Equal(1200, bmp.Width);
        }

        var baseStats = CardStatsRenderFixtures.CreateStandardStats();
        var cjkStats = baseStats with
        {
            Nickname = "旅人・神里綾華",
            PeriodDescription = "バージョン 5.4",
            BestWinRateCharacters =
            [
                new(1105, "神里綾華", string.Empty, "Cryo", 12, 9, 0.75f),
                ..baseStats.BestWinRateCharacters.Skip(1)
            ],
            SnapshotTrend =
            [
                new("パッチ5.4", DateTimeOffset.UtcNow.AddDays(-7), 10, 6, 0.6f),
                new("今週テスト", DateTimeOffset.UtcNow, 15, 10, 0.66f)
            ]
        };

        var dashboardCreator = sp.GetRequiredService<DashboardCardStatsImageCreator>();
        await using (var s = await dashboardCreator.CreateImageAsync(cjkStats))
        {
            using var bmp = SKBitmap.Decode(s);
            Assert.NotNull(bmp);
            Assert.Equal(1200, bmp.Width);
        }

        var chartsCreator = sp.GetRequiredService<ChartsCardStatsImageCreator>();
        await using (var s = await chartsCreator.CreateImageAsync(cjkStats))
        {
            using var bmp = SKBitmap.Decode(s);
            Assert.NotNull(bmp);
            Assert.Equal(1200, bmp.Width);
        }

        var deckCreator = sp.GetRequiredService<GameBackgroundDeckImageCreator>();
        deckCreator.Options = new GameBackgroundDeckImageOptions { Author = "旅人・蛍" };
        await using (var s = await deckCreator.CreateImageAsync(DeckRenderFixtures.CreateStandardDeck()))
        {
            using var bmp = SKBitmap.Decode(s);
            Assert.NotNull(bmp);
        }
    }
}
