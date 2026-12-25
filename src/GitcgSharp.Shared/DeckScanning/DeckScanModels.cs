namespace GitcgSharp.Shared.DeckScanning;

public sealed record DeckCardCatalogEntry(
    int CardId,
    string Name,
    string IconUri,
    DeckCardKind Kind
);

public sealed record DeckCardCatalogSnapshot(
    IReadOnlyList<DeckCardCatalogEntry> RoleCards,
    IReadOnlyList<DeckCardCatalogEntry> ActionCards
);

public sealed record DeckScanCandidate(
    int CardId,
    string Name,
    double Score
);

public sealed record DeckSlotScanMatch(
    int SlotIndex,
    DeckCardKind Kind,
    int MatchedCardId,
    string MatchedCardName,
    double TopScore,
    double SecondScore,
    double MarginToSecond,
    bool NeedsReview,
    IReadOnlyList<DeckScanCandidate> Candidates
);

public sealed record DeckImageScanRequest(
    ReadOnlyMemory<byte> ImageBytes,
    string? ContentType = null,
    string? FileName = null,
    string Lang = "en-us"
);

public sealed record DeckImageScanResult(
    bool Succeeded,
    DeckScanFailureReason FailureReason,
    string? ErrorMessage,
    IReadOnlyList<int> RoleCardIds,
    IReadOnlyList<int> ActionCardIds,
    string? SharingCode,
    IReadOnlyList<DeckSlotScanMatch> RoleMatches,
    IReadOnlyList<DeckSlotScanMatch> ActionMatches,
    bool NeedsReview,
    string? LayoutName
)
{
    public IReadOnlyList<DeckSlotScanMatch> FlaggedSlots =>
        [.. RoleMatches.Where(x => x.NeedsReview), .. ActionMatches.Where(x => x.NeedsReview)];

    public static DeckImageScanResult Failure(
        DeckScanFailureReason reason,
        string errorMessage
    ) => new(
        Succeeded: false,
        FailureReason: reason,
        ErrorMessage: errorMessage,
        RoleCardIds: [],
        ActionCardIds: [],
        SharingCode: null,
        RoleMatches: [],
        ActionMatches: [],
        NeedsReview: false,
        LayoutName: null
    );

    public static DeckImageScanResult Success(
        IReadOnlyList<int> roleCardIds,
        IReadOnlyList<int> actionCardIds,
        string? sharingCode,
        IReadOnlyList<DeckSlotScanMatch> roleMatches,
        IReadOnlyList<DeckSlotScanMatch> actionMatches,
        string layoutName,
        DeckScanFailureReason failureReason = DeckScanFailureReason.None,
        string? errorMessage = null
    )
    {
        var needsReview = roleMatches.Any(x => x.NeedsReview) || actionMatches.Any(x => x.NeedsReview);
        return new DeckImageScanResult(
            Succeeded: true,
            FailureReason: failureReason,
            ErrorMessage: errorMessage,
            RoleCardIds: roleCardIds,
            ActionCardIds: actionCardIds,
            SharingCode: sharingCode,
            RoleMatches: roleMatches,
            ActionMatches: actionMatches,
            NeedsReview: needsReview,
            LayoutName: layoutName
        );
    }
}
