using GitcgSharp.Shared.DeckScanning;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace GitcgSkia.DeckScanning;

public sealed class DeckImageScannerService(
    IDeckCardCatalogProvider catalogProvider,
    IDeckCodeEncoder codeEncoder,
    CardFingerprintIndexService fingerprintIndexService,
    IDeckImageScanFallback fallback,
    IOptions<DeckImageScannerOptions> rawOptions,
    ILogger<DeckImageScannerService> logger
) : IDeckImageScannerService
{
    private const int TopCandidateCount = 3;

    public async ValueTask<DeckImageScanResult> ScanAsync(
        DeckImageScanRequest request,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var options = rawOptions.Value;
        var layout = DeckImageLayoutSpec.Standard1200x1630;

        if (!DeckImageSlicer.TryDecodeAndNormalize(
                request.ImageBytes,
                request.ContentType,
                options,
                layout,
                out var decodedCanvas,
                out var failureReason,
                out var errorMessage))
        {
            var failureResult = DeckImageScanResult.Failure(
                failureReason,
                errorMessage ?? "Unable to decode deck image."
            );

            if (failureReason == DeckScanFailureReason.UnsupportedLayout)
            {
                var fallbackResult = await TryInvokeFallbackAsync(request, failureResult, cancellationToken);
                if (fallbackResult is not null)
                    return fallbackResult;
            }

            return failureResult;
        }

        CardFingerprintIndex? index;
        using (var canvas = decodedCanvas!)
        {
            index = await TryLoadFingerprintIndexAsync(request.Lang, cancellationToken);
            if (index is null)
            {
                return DeckImageScanResult.Failure(
                    DeckScanFailureReason.CatalogUnavailable,
                    "Card catalog is currently unavailable. Please try again later."
                );
            }

            var roleMatches = MatchSlots(
                canvas.Bitmap,
                layout.GetRoleSlotRects(),
                DeckCardKind.Role,
                index.RoleCards,
                options,
                cancellationToken
            );

            var actionMatches = MatchSlots(
                canvas.Bitmap,
                layout.GetActionSlotRects(),
                DeckCardKind.Action,
                index.ActionCards,
                options,
                cancellationToken
            );

            var primaryResult = await BuildEncodedResultAsync(
                roleMatches,
                actionMatches,
                request.Lang,
                layout.Name,
                cancellationToken
            );

            if (!primaryResult.Succeeded || !primaryResult.NeedsReview)
                return primaryResult;

            return await TryInvokeFallbackAsync(request, primaryResult, cancellationToken) ?? primaryResult;
        }
    }

    private async ValueTask<CardFingerprintIndex?> TryLoadFingerprintIndexAsync(
        string lang,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var catalog = await catalogProvider.GetCatalogAsync(lang, cancellationToken);
            return await fingerprintIndexService.GetOrBuildAsync(catalog, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to load card catalog or build deck scanner fingerprint index.");
            return null;
        }
    }

    private async ValueTask<DeckImageScanResult> BuildEncodedResultAsync(
        List<DeckSlotScanMatch> roleMatches,
        List<DeckSlotScanMatch> actionMatches,
        string lang,
        string layoutName,
        CancellationToken cancellationToken
    )
    {
        var roleIds = roleMatches.Select(x => x.MatchedCardId).ToArray();
        var actionIds = actionMatches.Select(x => x.MatchedCardId).ToArray();
        var needsReview = roleMatches.Any(x => x.NeedsReview) || actionMatches.Any(x => x.NeedsReview);

        string? sharingCode;
        string? errorMessage = null;
        try
        {
            sharingCode = await codeEncoder.EncodeAsync(roleIds, actionIds, lang, cancellationToken);
            if (string.IsNullOrWhiteSpace(sharingCode))
            {
                errorMessage = "Matched deck cards, but the encoder returned an empty sharing code.";
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to encode sharing code for scanned deck.");
            sharingCode = null;
            errorMessage = "Matched deck cards, but failed to encode a 68-character sharing code.";
        }

        if (errorMessage is not null)
        {
            return new DeckImageScanResult(
                Succeeded: false,
                FailureReason: DeckScanFailureReason.EncodingFailed,
                ErrorMessage: errorMessage,
                RoleCardIds: roleIds,
                ActionCardIds: actionIds,
                SharingCode: null,
                RoleMatches: roleMatches,
                ActionMatches: actionMatches,
                NeedsReview: needsReview,
                LayoutName: layoutName
            );
        }

        return DeckImageScanResult.Success(
            roleCardIds: roleIds,
            actionCardIds: actionIds,
            sharingCode: sharingCode,
            roleMatches: roleMatches,
            actionMatches: actionMatches,
            layoutName: layoutName
        );
    }

    internal static List<DeckSlotScanMatch> MatchSlots(
        SKBitmap normalizedCanvas,
        IReadOnlyList<DeckSlotRect> slots,
        DeckCardKind kind,
        IReadOnlyList<CardArtworkFingerprint> catalogFingerprints,
        DeckImageScannerOptions options,
        CancellationToken cancellationToken = default
    )
    {
        var matches = new List<DeckSlotScanMatch>(slots.Count);

        for (var i = 0; i < slots.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var slot = slots[i];
            using var slotBitmap = DeckImageSlicer.SliceSlot(normalizedCanvas, slot, options.InnerCropRatio);
            var descriptor = CardArtworkDescriptorExtractor.Extract(slotBitmap);

            var match = MatchDescriptor(slot.SlotIndex, kind, descriptor, catalogFingerprints, options);
            matches.Add(match);
        }

        return matches;
    }

    internal static DeckSlotScanMatch MatchDescriptor(
        int slotIndex,
        DeckCardKind kind,
        CardArtworkDescriptor descriptor,
        IReadOnlyList<CardArtworkFingerprint> catalogFingerprints,
        DeckImageScannerOptions options
    )
    {
        var topCandidates = new List<DeckScanCandidate>(TopCandidateCount + 1);

        for (var i = 0; i < catalogFingerprints.Count; i++)
        {
            var entry = catalogFingerprints[i];
            var score = CardArtworkDescriptorExtractor.ComputeSimilarity(descriptor, entry.Descriptor);

            if (topCandidates.Count < TopCandidateCount || score > topCandidates[^1].Score)
            {
                var insertAt = topCandidates.Count;
                while (insertAt > 0 && score > topCandidates[insertAt - 1].Score)
                {
                    insertAt--;
                }

                topCandidates.Insert(insertAt, new DeckScanCandidate(entry.CardId, entry.Name, score));
                if (topCandidates.Count > TopCandidateCount)
                {
                    topCandidates.RemoveAt(topCandidates.Count - 1);
                }
            }
        }

        var best = topCandidates[0];
        var hasSecond = topCandidates.Count > 1;
        var secondScore = hasSecond ? topCandidates[1].Score : 0.0;
        var margin = hasSecond ? best.Score - secondScore : best.Score;

        var needsReview =
            best.Score < options.ConfidenceThreshold ||
            (hasSecond && margin < options.MinScoreMargin);

        return new DeckSlotScanMatch(
            SlotIndex: slotIndex,
            Kind: kind,
            MatchedCardId: best.CardId,
            MatchedCardName: best.Name,
            TopScore: best.Score,
            SecondScore: secondScore,
            MarginToSecond: margin,
            NeedsReview: needsReview,
            Candidates: topCandidates
        );
    }

    private async ValueTask<DeckImageScanResult?> TryInvokeFallbackAsync(
        DeckImageScanRequest request,
        DeckImageScanResult primaryResult,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await fallback.TryFallbackAsync(request, primaryResult, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Deck image scan fallback failed; returning primary scanner result.");
            return null;
        }
    }
}
