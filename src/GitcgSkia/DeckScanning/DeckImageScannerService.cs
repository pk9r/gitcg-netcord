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

        CardFingerprintIndex index;
        try
        {
            var catalog = await catalogProvider.GetCatalogAsync(request.Lang, cancellationToken);
            index = await fingerprintIndexService.GetOrBuildAsync(catalog, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            decodedCanvas?.Dispose();
            throw;
        }
        catch (Exception ex)
        {
            decodedCanvas?.Dispose();
            logger.LogError(ex, "Failed to load card catalog or build deck scanner fingerprint index.");
            return DeckImageScanResult.Failure(
                DeckScanFailureReason.CatalogUnavailable,
                "Card catalog is currently unavailable. Please try again later."
            );
        }

        List<DeckSlotScanMatch> roleMatches;
        List<DeckSlotScanMatch> actionMatches;
        using (var canvas = decodedCanvas!)
        {
            roleMatches = MatchSlots(
                canvas.Bitmap,
                layout.GetRoleSlotRects(),
                DeckCardKind.Role,
                index.RoleCards,
                options,
                cancellationToken
            );

            actionMatches = MatchSlots(
                canvas.Bitmap,
                layout.GetActionSlotRects(),
                DeckCardKind.Action,
                index.ActionCards,
                options,
                cancellationToken
            );
        }

        var roleIds = roleMatches.Select(x => x.MatchedCardId).ToArray();
        var actionIds = actionMatches.Select(x => x.MatchedCardId).ToArray();

        string? sharingCode;
        try
        {
            sharingCode = await codeEncoder.EncodeAsync(roleIds, actionIds, request.Lang, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to encode sharing code for scanned deck.");
            return new DeckImageScanResult(
                Succeeded: false,
                FailureReason: DeckScanFailureReason.EncodingFailed,
                ErrorMessage: "Matched deck cards, but failed to encode a 68-character sharing code.",
                RoleCardIds: roleIds,
                ActionCardIds: actionIds,
                SharingCode: null,
                RoleMatches: roleMatches,
                ActionMatches: actionMatches,
                NeedsReview: roleMatches.Any(x => x.NeedsReview) || actionMatches.Any(x => x.NeedsReview),
                LayoutName: layout.Name
            );
        }

        if (string.IsNullOrWhiteSpace(sharingCode))
        {
            return new DeckImageScanResult(
                Succeeded: false,
                FailureReason: DeckScanFailureReason.EncodingFailed,
                ErrorMessage: "Matched deck cards, but the encoder returned an empty sharing code.",
                RoleCardIds: roleIds,
                ActionCardIds: actionIds,
                SharingCode: null,
                RoleMatches: roleMatches,
                ActionMatches: actionMatches,
                NeedsReview: roleMatches.Any(x => x.NeedsReview) || actionMatches.Any(x => x.NeedsReview),
                LayoutName: layout.Name
            );
        }

        var primaryResult = DeckImageScanResult.Success(
            roleCardIds: roleIds,
            actionCardIds: actionIds,
            sharingCode: sharingCode,
            roleMatches: roleMatches,
            actionMatches: actionMatches,
            layoutName: layout.Name
        );

        if (primaryResult.NeedsReview)
        {
            var fallbackResult = await TryInvokeFallbackAsync(request, primaryResult, cancellationToken);
            if (fallbackResult is not null)
                return fallbackResult;
        }

        return primaryResult;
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
