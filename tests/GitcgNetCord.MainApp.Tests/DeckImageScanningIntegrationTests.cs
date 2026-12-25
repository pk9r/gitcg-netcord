using System.Net;
using GitcgNetCord.MainApp.GatewayHandlers;
using GitcgNetCord.MainApp.Infrastructure.DeckScanning;
using GitcgSharp.Shared.DeckScanning;
using NetCord;
using NetCord.Rest;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public sealed class DeckImageScanningIntegrationTests
{
    private const string SampleSharingCode = "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";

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

    private sealed class StubHttpClientFactory(Func<HttpResponseMessage> handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new DelegateHandler(handler));
    }

    private sealed class DelegateHandler(Func<HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler());
    }
}
