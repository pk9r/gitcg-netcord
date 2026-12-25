namespace GitcgNetCord.Tournament.Components.StarCup.Models;

public enum BroadcastLanguage
{
    Vi,
    En
}

public enum StarCupMatchFormat
{
    Bo1Timed40,
    Bo3SwapArmageddon,
    GrandFinalCrownBo5Bo7
}

public enum PlayerSide
{
    Left,
    Right
}

public enum DeckSlotStatus
{
    Remaining,
    Active,
    Won,
    Banned,
    Hidden
}

public sealed record CharacterChip(
    string Name,
    string Element,
    string ShortCode
);

public sealed record DeckCardEntry(
    string Name,
    int Count,
    string Category
);

public sealed record StarCupDeckSlot(
    string Id,
    string Label,
    string SharingCode,
    DeckSlotStatus Status,
    IReadOnlyList<CharacterChip> Characters,
    IReadOnlyList<DeckCardEntry> ActionCards,
    bool IsOptionalDeck3 = false,
    bool IsHiddenUntilReveal = false
);

public sealed record StarCupPlayerView(
    string Id,
    string Name,
    string Uid,
    string SeedTag,
    string BracketOrigin,
    int SeriesWins,
    string Initials,
    IReadOnlyList<StarCupDeckSlot> Decks
);

public sealed record StarCupArmageddonView(
    bool IsActive,
    string AuctionMode,
    int StartingRoundLimit,
    string FirstBidderName,
    string WinnerName,
    PlayerSide WinnerSide,
    int BidRoundLimit,
    int CurrentRound,
    bool IsDeck3Revealed
)
{
    public bool IsExceeded => IsActive && CurrentRound > BidRoundLimit;
}

public sealed record StarCupBrandingConfig(
    string Title,
    string Subtitle,
    string PrimaryHex,
    string AccentHex,
    string LogoUrl,
    string LowerThirdLeft,
    string LowerThirdRight
);

public sealed record StarCupMatchView(
    string Id,
    string StageLabelVi,
    string StageLabelEn,
    string RoundLabelVi,
    string RoundLabelEn,
    StarCupMatchFormat Format,
    int GameNumber,
    string GameDeckRuleVi,
    string GameDeckRuleEn,
    int? TimerRemainingSeconds,
    bool IsOverdue,
    bool AreInitialDecksRevealed,
    PlayerSide? CrownHolder,
    PlayerSide? CheckmateFor,
    bool IsSuddenDeathGame7,
    StarCupPlayerView LeftPlayer,
    StarCupPlayerView RightPlayer,
    StarCupArmageddonView? Armageddon,
    string CasterNotes
);

public sealed record StarCupBroadcastSnapshot(
    BroadcastLanguage Language,
    string FeaturedMatchId,
    bool ShowCardListOnOverlay,
    PlayerSide CardListOverlaySide,
    bool CutoutPreviewMode,
    bool IsVdoPlaceholderVisible,
    StarCupBrandingConfig Branding,
    IReadOnlyList<StarCupMatchView> Matches
)
{
    public StarCupMatchView FeaturedMatch =>
        Matches.FirstOrDefault(m => m.Id == FeaturedMatchId) ?? Matches[0];
}
