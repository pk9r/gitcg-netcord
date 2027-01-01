using GitcgNetCord.MainApp.Enums;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgSharp.Shared.DeckScanning;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder;

public sealed record ImportedDeckResult(
    bool Succeeded,
    string? ErrorMessage,
    IReadOnlyList<int> RoleCardIds,
    IReadOnlyList<int> ActionCardIds,
    string? SharingCode,
    bool NeedsReview,
    IReadOnlyList<DeckSlotScanMatch> FlaggedSlots
)
{
    public static ImportedDeckResult Fail(string message) =>
        new(false, message, [], [], null, false, []);
}

public sealed class MatchDeckImportService(
    HoyolabDecoder hoyolabDecoder,
    IDeckImageScannerService deckImageScanner
)
{
    public async Task<ImportedDeckResult> ImportFromSharingCodeAsync(
        string sharingCode,
        string lang = "en-us"
    )
    {
        if (string.IsNullOrWhiteSpace(sharingCode))
        {
            return ImportedDeckResult.Fail("Sharing code is required.");
        }

        var trimmed = sharingCode.Trim();
        var decoded = await hoyolabDecoder.DecodeAsync(
            trimmed,
            SharingCodeValidationRuleType.Playable,
            lang
        );

        if (decoded.Validate.Failed || decoded.Deck is null)
        {
            var err = decoded.Validate.FailureMessage ?? "Failed to decode sharing code.";
            return ImportedDeckResult.Fail(err);
        }

        var roles = decoded.Deck.RoleCards.Select(r => r.Basic.ItemId).ToArray();
        var actions = decoded.Deck.ActionCards.Select(a => a.Basic.ItemId).ToArray();

        return new ImportedDeckResult(
            Succeeded: true,
            ErrorMessage: null,
            RoleCardIds: roles,
            ActionCardIds: actions,
            SharingCode: trimmed,
            NeedsReview: false,
            FlaggedSlots: []
        );
    }

    public async Task<ImportedDeckResult> ImportFromImageAsync(
        ReadOnlyMemory<byte> imageBytes,
        string? contentType,
        string? fileName,
        string lang = "en-us",
        CancellationToken cancellationToken = default
    )
    {
        var scanResult = await deckImageScanner.ScanAsync(
            new DeckImageScanRequest(imageBytes, contentType, fileName, lang),
            cancellationToken
        );

        if (!scanResult.Succeeded)
        {
            return ImportedDeckResult.Fail(scanResult.ErrorMessage ?? "Failed to scan deck image.");
        }

        return new ImportedDeckResult(
            Succeeded: true,
            ErrorMessage: null,
            RoleCardIds: scanResult.RoleCardIds,
            ActionCardIds: scanResult.ActionCardIds,
            SharingCode: scanResult.SharingCode,
            NeedsReview: scanResult.NeedsReview,
            FlaggedSlots: scanResult.FlaggedSlots
        );
    }
}
