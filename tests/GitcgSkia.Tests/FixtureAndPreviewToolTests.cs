using System.Net;
using GitcgSkia.Preview;
using GitcgSkia.Preview.Fixtures;
using SkiaSharp;
using Xunit;

namespace GitcgSkia.Tests;

public class FixtureAndPreviewToolTests
{
    [Fact]
    public async Task SyntheticIconHandler_ProducesDeterministicDifferentiatedPngsAndFailureResponses()
    {
        using var handler = new SyntheticIconHttpMessageHandler();
        using var client = new HttpClient(handler);

        var bytesA1 = await client.GetByteArrayAsync("https://example.invalid/role/hydro_furina.png");
        var bytesA2 = await client.GetByteArrayAsync("https://example.invalid/role/hydro_furina.png");
        var bytesB = await client.GetByteArrayAsync("https://example.invalid/role/pyro_bennett.png");
        var bytesSmall = await client.GetByteArrayAsync("https://example.invalid/role/hydro_furina_small.png");

        Assert.Equal(bytesA1, bytesA2);
        Assert.NotEqual(bytesA1, bytesB);

        using var bmpCard = SKBitmap.Decode(bytesA1);
        Assert.NotNull(bmpCard);
        Assert.Equal(210, bmpCard.Width);
        Assert.Equal(360, bmpCard.Height);

        using var bmpSmall = SKBitmap.Decode(bytesSmall);
        Assert.NotNull(bmpSmall);
        Assert.Equal(128, bmpSmall.Width);
        Assert.Equal(128, bmpSmall.Height);

        using var brokenResponse = await client.GetAsync("https://example.invalid/char/broken.png");
        Assert.Equal(HttpStatusCode.NotFound, brokenResponse.StatusCode);

        var corruptBytes = await client.GetByteArrayAsync("https://example.invalid/char/corrupt.png");
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, corruptBytes);
    }

    [Fact]
    public void OfflineFixtures_AreWellFormedForAllDeckAndStatsScenarios()
    {
        var stdDeck = DeckRenderFixtures.CreateStandardDeck();
        var altDeck = DeckRenderFixtures.CreateAlternateDeck();
        Assert.Equal(3, stdDeck.RoleCards.Count);
        Assert.Equal(30, stdDeck.ActionCards.Count);
        Assert.Equal(3, altDeck.RoleCards.Count);
        Assert.Equal(30, altDeck.ActionCards.Count);

        var stdStats = CardStatsRenderFixtures.CreateStandardStats();
        var edgeStats = CardStatsRenderFixtures.CreateEdgeCaseStats();
        Assert.True(stdStats.SnapshotTrend.Count >= 2);
        Assert.Single(edgeStats.SnapshotTrend);
        Assert.Empty(edgeStats.BestWinRateCharacters);
    }

    [Fact]
    public void PreviewCliOptions_ValidatesCreatorAndSharingCodeLength()
    {
        var (okOpts, okErr) = PreviewCliOptions.Parse(["--creator", "deck-simplest,stats-charts", "--out", "out-dir"]);
        Assert.Null(okErr);
        Assert.NotNull(okOpts);
        Assert.True(okOpts.IncludesCreator("deck-simplest"));
        Assert.True(okOpts.IncludesCreator("stats-charts"));
        Assert.False(okOpts.IncludesCreator("deck-gamebg"));

        var (badCreatorOpts, badCreatorErr) = PreviewCliOptions.Parse(["--creator", "invalid-creator"]);
        Assert.Null(badCreatorOpts);
        Assert.Contains("Unknown creator", badCreatorErr);

        var (badCodeOpts, badCodeErr) = PreviewCliOptions.Parse(["--live", "SHORTCODE"]);
        Assert.Null(badCodeOpts);
        Assert.Contains("68 characters", badCodeErr);
    }

    [Fact]
    public async Task PreviewRunner_FiltersByCreatorAndRejectsStatsOnlyInLiveMode()
    {
        var tempOut = Path.Combine(Path.GetTempPath(), $"gitcg-preview-test-{Guid.NewGuid():N}");
        try
        {
            var (opts, err) = PreviewCliOptions.Parse(["--creator", "deck-simplest", "--out", tempOut]);
            Assert.Null(err);
            Assert.NotNull(opts);

            using var stdout = new StringWriter();
            using var stderr = new StringWriter();
            var exitCode = await PreviewRunner.RunAsync(opts, stdout, stderr);

            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(Path.Combine(tempOut, "deck-simplest-standard.png")));
            Assert.True(File.Exists(Path.Combine(tempOut, "deck-simplest-custom.png")));
            Assert.False(File.Exists(Path.Combine(tempOut, "stats-charts-standard.png")));

            var galleryHtml = await File.ReadAllTextAsync(Path.Combine(tempOut, "index.html"));
            Assert.Contains("deck-simplest-standard.png", galleryHtml);

            var validLengthCode = new string('A', 68);
            var (liveStatsOpts, liveErr) = PreviewCliOptions.Parse(["--live", validLengthCode, "--creator", "stats-charts", "--out", tempOut]);
            Assert.Null(liveErr);
            Assert.NotNull(liveStatsOpts);

            using var liveOut = new StringWriter();
            using var liveErrWriter = new StringWriter();
            var liveExitCode = await PreviewRunner.RunAsync(liveStatsOpts, liveOut, liveErrWriter);
            Assert.Equal(1, liveExitCode);
            Assert.Contains("only supports deck creators", liveErrWriter.ToString());
        }
        finally
        {
            if (Directory.Exists(tempOut))
            {
                Directory.Delete(tempOut, recursive: true);
            }
        }
    }

    [Fact]
    public async Task DiskCachingHandler_CachesSuccessfulGetAndSkipsInnerHandlerOnSecondCall()
    {
        var cacheDir = Path.Combine(Path.GetTempPath(), $"gitcg-cache-test-{Guid.NewGuid():N}");
        try
        {
            var inner = new CountingInnerHandler();
            using var diskHandler = new DiskCachingHttpMessageHandler(cacheDir, inner);
            using var client = new HttpClient(diskHandler);

            var first = await client.GetByteArrayAsync("https://example.invalid/test-icon.png");
            var second = await client.GetByteArrayAsync("https://example.invalid/test-icon.png");

            Assert.Equal(new byte[] { 9, 8, 7 }, first);
            Assert.Equal(first, second);
            Assert.Equal(1, inner.CallCount);
        }
        finally
        {
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }
    }

    private sealed class CountingInnerHandler : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([9, 8, 7])
            });
        }
    }
}
