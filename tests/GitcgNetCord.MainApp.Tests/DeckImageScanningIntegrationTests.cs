using System.Diagnostics;
using System.Net;
using GitcgNetCord.MainApp.Commands.ContextMenus;
using GitcgNetCord.MainApp.GatewayHandlers;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure.DeckScanning;
using GitcgSharp.Shared.DeckScanning;
using GitcgSkia;
using GitcgSkia.DeckScanning;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NetCord;
using NetCord.Rest;
using NetCord.Services.ApplicationCommands;
using SkiaSharp;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public sealed class DeckImageScanningIntegrationTests
{
    private const string SampleSharingCode = "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";

    [Fact]
    public void ScanDeckImageMessageCommand_BindsTargetMessageAfterContext_ForNetCordDI()
    {
        // Regression test for #113: NetCord resolves parameters before ApplicationCommandContext from DI,
        // and treats parameters after ApplicationCommandContext as command parameters (RestMessage target).
        var method = typeof(ScanDeckImageMessageCommand).GetMethod(nameof(ScanDeckImageMessageCommand.ExecuteAsync));
        Assert.NotNull(method);

        var parameters = method!.GetParameters();
        var contextIndex = Array.FindIndex(parameters, p => p.ParameterType == typeof(ApplicationCommandContext));
        Assert.True(contextIndex >= 0, "Expected ApplicationCommandContext parameter.");

        var diParameters = parameters.Take(contextIndex).ToArray();
        var commandParameters = parameters.Skip(contextIndex + 1).ToArray();

        Assert.DoesNotContain(diParameters, p => p.ParameterType == typeof(RestMessage));
        var targetParam = Assert.Single(commandParameters);
        Assert.Equal(typeof(RestMessage), targetParam.ParameterType);

        // Verify NetCord's ApplicationCommandService accepts the handler signature cleanly.
        var commandService = new ApplicationCommandService<ApplicationCommandContext>();
        commandService.AddMessageCommand(new MessageCommandBuilder(
            ScanDeckImageMessageCommand.CommandName,
            ScanDeckImageMessageCommand.ExecuteAsync
        ));
    }

    [Fact]
    public void CardCodeGatewayHandler_TextCodeTakesPrecedenceOverImageScan()
    {
        Assert.False(CardCodeGatewayHandler.ShouldScanImageAttachments(validTextCodeCount: 1));
        Assert.False(CardCodeGatewayHandler.ShouldScanImageAttachments(validTextCodeCount: 3));
        Assert.True(CardCodeGatewayHandler.ShouldScanImageAttachments(validTextCodeCount: 0));
    }

    [Fact]
    public void CardCodeGatewayHandler_DetermineImageScanAction_HandlesLimitsAndInvalidAttachments()
    {
        var options = new DeckImageScannerOptions { MaxAttachmentsPerMessage = 4 };

        // No image attachments -> preserve ❌ behavior.
        var textOnly = DeckImageAttachmentDownloader.SelectImageAttachments(
            [CreateAttachment("notes.txt", "text/plain", 120)], options);
        Assert.Equal(CardCodeGatewayHandler.ImageScanAction.ReactFailure,
            CardCodeGatewayHandler.DetermineImageScanAction(textOnly));

        // Oversized or unsupported MIME only -> ❌ without downloading.
        var oversizedOnly = DeckImageAttachmentDownloader.SelectImageAttachments(
            [CreateAttachment("huge.png", "image/png", options.MaxFileSizeBytes + 1)], options);
        Assert.Equal(CardCodeGatewayHandler.ImageScanAction.ReactFailure,
            CardCodeGatewayHandler.DetermineImageScanAction(oversizedOnly));

        var gifOnly = DeckImageAttachmentDownloader.SelectImageAttachments(
            [CreateAttachment("meme.gif", "image/gif", 1024)], options);
        Assert.Equal(CardCodeGatewayHandler.ImageScanAction.ReactFailure,
            CardCodeGatewayHandler.DetermineImageScanAction(gifOnly));

        // >4 images -> ignore silently to prevent spam spikes.
        var tooMany = DeckImageAttachmentDownloader.SelectImageAttachments(
            Enumerable.Range(1, 5).Select(i => CreateAttachment($"deck{i}.png", "image/png", 1024)), options);
        Assert.Equal(CardCodeGatewayHandler.ImageScanAction.IgnoreSilently,
            CardCodeGatewayHandler.DetermineImageScanAction(tooMany));

        // Valid PNG attachment (including missing content-type resolved via extension) -> scan.
        var valid = DeckImageAttachmentDownloader.SelectImageAttachments(
            [CreateAttachment("deck.png", null, 50_000)], options);
        Assert.Equal(CardCodeGatewayHandler.ImageScanAction.Scan,
            CardCodeGatewayHandler.DetermineImageScanAction(valid));
    }

    [Fact]
    public async Task AttachmentDownloader_EnforcesStreamingSizeLimit_AndRejectsBadMimeBeforeNetwork()
    {
        var calls = 0;
        var factory = new StubHttpClientFactory(() =>
        {
            calls++;
            // Stream 1024 bytes with NO Content-Length header to test streaming cap.
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new MemoryStream(new byte[1024]))
            };
        });

        var downloader = new DeckImageAttachmentDownloader(factory);
        var options = new DeckImageScannerOptions { MaxFileSizeBytes = 512 };

        var badMimeResult = await downloader.DownloadAsync(
            CreateAttachment("anim.gif", "image/gif", 100), options);
        Assert.False(badMimeResult.Succeeded);
        Assert.Equal(0, calls);

        var oversizedStreamResult = await downloader.DownloadAsync(
            CreateAttachment("deck.png", "image/png", 200), options);
        Assert.False(oversizedStreamResult.Succeeded);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void FormatLowConfidenceWarning_AndBuildDeckContainer_IncludeEnglishWarningsAndCopyButton()
    {
        var lowSlot = new DeckSlotScanMatch(
            SlotIndex: 2,
            Kind: DeckCardKind.Role,
            MatchedCardId: 1101,
            MatchedCardName: "Ganyu",
            TopScore: 0.72,
            SecondScore: 0.70,
            MarginToSecond: 0.02,
            NeedsReview: true,
            Candidates:
            [
                new DeckScanCandidate(1101, "Ganyu", 0.72),
                new DeckScanCandidate(1102, "Diona", 0.70)
            ]
        );

        var highSlot = new DeckSlotScanMatch(
            SlotIndex: 1,
            Kind: DeckCardKind.Action,
            MatchedCardId: 332004,
            MatchedCardName: "Leave It to Me!",
            TopScore: 0.99,
            SecondScore: 0.45,
            MarginToSecond: 0.54,
            NeedsReview: false,
            Candidates: [new DeckScanCandidate(332004, "Leave It to Me!", 0.99)]
        );

        var scanWithWarning = DeckImageScanResult.Success(
            roleCardIds: [1101, 1101, 1101],
            actionCardIds: Enumerable.Repeat(332004, 30).ToArray(),
            sharingCode: SampleSharingCode,
            roleMatches: [lowSlot],
            actionMatches: [highSlot],
            layoutName: DeckImageLayoutSpec.Standard1200x1630.Name
        );

        var warning = DeckImageAttachmentDownloader.FormatLowConfidenceWarning(scanWithWarning);
        Assert.NotNull(warning);
        Assert.Contains("Low-confidence slots detected", warning);
        Assert.Contains("Role #2", warning);
        Assert.Contains("Ganyu (`1101`, 72%)", warning);
        Assert.Contains("Diona (`1102`, 70%)", warning);

        var containerWithWarning = DeckImageAttachmentDownloader.BuildDeckContainer(
            "Scanned Deck", "attachment://deck.png", SampleSharingCode, scanWithWarning);
        Assert.NotNull(containerWithWarning.AccentColor);
        Assert.Equal(System.Drawing.Color.Orange.ToArgb() & 0xFFFFFF, containerWithWarning.AccentColor!.Value.RawValue);

        var cleanScan = DeckImageScanResult.Success(
            roleCardIds: [1101, 1101, 1101],
            actionCardIds: Enumerable.Repeat(332004, 30).ToArray(),
            sharingCode: SampleSharingCode,
            roleMatches: [],
            actionMatches: [highSlot],
            layoutName: DeckImageLayoutSpec.Standard1200x1630.Name
        );

        Assert.Null(DeckImageAttachmentDownloader.FormatLowConfidenceWarning(cleanScan));
        var cleanContainer = DeckImageAttachmentDownloader.BuildDeckContainer(
            "Scanned Deck", "attachment://deck.png", SampleSharingCode, cleanScan);
        Assert.Equal(System.Drawing.Color.Purple.ToArgb() & 0xFFFFFF, cleanContainer.AccentColor!.Value.RawValue);
    }

    private static Attachment CreateAttachment(string fileName, string? contentType, long size)
    {
        var model = new NetCord.JsonModels.JsonAttachment
        {
            Id = 123456789012345678UL,
            FileName = fileName,
            ContentType = contentType,
            Size = size,
            Url = $"https://cdn.discordapp.com/attachments/1/2/{fileName}",
            ProxyUrl = $"https://media.discordapp.net/attachments/1/2/{fileName}"
        };
        return new Attachment(model);
    }

    [Fact]
    public async Task DeckFingerprintWarmupWorker_WarmsSharedEnUsCatalog_AndSubsequentLookupHitsCache()
    {
        var roleBytes = CreateTestCardPngBytes(new SKColor(180, 90, 70));
        var actionBytes = CreateTestCardPngBytes(new SKColor(70, 140, 200));

        var catalog = new DeckCardCatalogSnapshot(
            RoleCards: [new DeckCardCatalogEntry(1101, "Ganyu", "https://example.test/role.png", DeckCardKind.Role)],
            ActionCards: [new DeckCardCatalogEntry(332001, "Support", "https://example.test/action.png", DeckCardKind.Action)]
        );

        var requestedLangs = new List<string>();
        var catalogProvider = new StubCatalogProvider((lang, _) =>
        {
            requestedLangs.Add(lang);
            return ValueTask.FromResult(catalog);
        });

        var imageRequests = 0;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHybridCache();
        services.Configure<DeckImageScannerOptions>(opt => opt.MaxConcurrentArtworkDownloads = 2);
        services.AddSingleton(sp => new ImageCacheService(new HttpClient(new DelegateHandler(req =>
        {
            Interlocked.Increment(ref imageRequests);
            var bytes = req.RequestUri?.ToString().EndsWith("action.png", StringComparison.Ordinal) == true
                ? actionBytes
                : roleBytes;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(bytes)
            });
        })), sp.GetRequiredService<HybridCache>()));
        services.AddSingleton<CardFingerprintIndexService>();

        await using var provider = services.BuildServiceProvider();
        var indexService = provider.GetRequiredService<CardFingerprintIndexService>();
        using var worker = new DeckFingerprintWarmupWorker(
            catalogProvider,
            indexService,
            NullLogger<DeckFingerprintWarmupWorker>.Instance
        );

        await worker.StartAsync(CancellationToken.None);
        Assert.NotNull(worker.ExecuteTask);
        await worker.ExecuteTask!;
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal([DeckFingerprintWarmupWorker.WarmupLanguage], requestedLangs);
        Assert.Equal(2, imageRequests);

        // Subsequent scan/build reuses the warmed cache with zero extra downloads.
        var cached = await indexService.GetOrBuildAsync(catalog);
        Assert.Single(cached.RoleCards);
        Assert.Single(cached.ActionCards);
        Assert.Equal(2, imageRequests);
    }

    [Fact]
    public async Task DeckFingerprintWarmupWorker_IsolatesTransientFailure_WithoutThrowing()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHybridCache();
        services.AddSingleton(sp => new ImageCacheService(new HttpClient(new DelegateHandler(() =>
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))), sp.GetRequiredService<HybridCache>()));
        services.AddSingleton<CardFingerprintIndexService>();

        await using var provider = services.BuildServiceProvider();
        var indexService = provider.GetRequiredService<CardFingerprintIndexService>();

        var failingCatalog = new StubCatalogProvider((_, _) =>
            ValueTask.FromException<DeckCardCatalogSnapshot>(new HttpRequestException("HoYoLAB temporarily unavailable")));

        using var worker = new DeckFingerprintWarmupWorker(
            failingCatalog,
            indexService,
            NullLogger<DeckFingerprintWarmupWorker>.Instance
        );

        await worker.StartAsync(CancellationToken.None);
        Assert.NotNull(worker.ExecuteTask);
        await worker.ExecuteTask!;
        await worker.StopAsync(CancellationToken.None);

        Assert.True(worker.ExecuteTask!.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task DeckFingerprintWarmupWorker_HonorsShutdownCancellation()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHybridCache();
        services.AddSingleton(sp => new ImageCacheService(new HttpClient(new DelegateHandler(() =>
            new HttpResponseMessage(HttpStatusCode.OK))), sp.GetRequiredService<HybridCache>()));
        services.AddSingleton<CardFingerprintIndexService>();

        await using var provider = services.BuildServiceProvider();
        var indexService = provider.GetRequiredService<CardFingerprintIndexService>();

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelingCatalog = new StubCatalogProvider(async (_, ct) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            throw new UnreachableException();
        });

        using var worker = new DeckFingerprintWarmupWorker(
            cancelingCatalog,
            indexService,
            NullLogger<DeckFingerprintWarmupWorker>.Instance
        );

        using var cts = new CancellationTokenSource();
        await worker.StartAsync(cts.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await worker.StopAsync(CancellationToken.None);

        Assert.True(worker.ExecuteTask!.IsCompletedSuccessfully);
    }

    private static byte[] CreateTestCardPngBytes(SKColor color)
    {
        using var bitmap = new SKBitmap(64, 96, SKColorType.Rgba8888, SKAlphaType.Premul);
        bitmap.Erase(color);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 90);
        return data.ToArray();
    }

    private sealed class StubCatalogProvider(Func<string, CancellationToken, ValueTask<DeckCardCatalogSnapshot>> handler)
        : IDeckCardCatalogProvider
    {
        public ValueTask<DeckCardCatalogSnapshot> GetCatalogAsync(
            string lang = "en-us",
            CancellationToken cancellationToken = default
        ) => handler(lang, cancellationToken);
    }

    private sealed class StubHttpClientFactory(Func<HttpResponseMessage> handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new DelegateHandler(handler));
    }

    private sealed class DelegateHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        public DelegateHandler(Func<HttpResponseMessage> handler)
            : this(_ => Task.FromResult(handler()))
        {
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => handler(request);
    }
}
