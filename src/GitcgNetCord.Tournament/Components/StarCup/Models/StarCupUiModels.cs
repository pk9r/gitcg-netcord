using Microsoft.AspNetCore.WebUtilities;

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
)
{
    public int MaxStars => Format switch
    {
        StarCupMatchFormat.Bo1Timed40 => 1,
        StarCupMatchFormat.Bo3SwapArmageddon => 2,
        _ => 4
    };
}

public sealed record StarCupBroadcastSnapshot(
    BroadcastLanguage Language,
    string FeaturedMatchId,
    bool ShowCardListOnOverlay,
    PlayerSide CardListOverlaySide,
    bool CutoutPreviewMode,
    bool IsVdoEnabled,
    string VdoNinjaEmbedUrl,
    StarCupBrandingConfig Branding,
    IReadOnlyList<StarCupMatchView> Matches
)
{
    public const int CanvasWidth = 2560;
    public const int CanvasHeight = 1440;
    public const int GameWidth = 1920;
    public const int GameHeight = 1200;

    public StarCupMatchView FeaturedMatch =>
        Matches.FirstOrDefault(m => m.Id == FeaturedMatchId) ?? Matches[0];

    public bool HasValidVdoEmbedUrl =>
        Uri.TryCreate(VdoNinjaEmbedUrl, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && (uri.Host.Equals("vdo.ninja", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("www.vdo.ninja", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Appends cleanoutput and transparent so VDO.Ninja renders cleanly over the Winter Moon backdrop
    /// inside the exact native 1920×1200 (16:10) game slot.
    /// </summary>
    public string EffectiveVdoNinjaUrl
    {
        get
        {
            if (!HasValidVdoEmbedUrl)
            {
                return VdoNinjaEmbedUrl;
            }

            var uri = new Uri(VdoNinjaEmbedUrl);
            var query = QueryHelpers.ParseQuery(uri.Query)
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value.ToString(), StringComparer.OrdinalIgnoreCase);

            query.TryAdd("cleanoutput", "1");
            query.TryAdd("transparent", "1");

            var baseUrl = $"{uri.Scheme}://{uri.Authority}{uri.AbsolutePath}";
            return QueryHelpers.AddQueryString(baseUrl, query!);
        }
    }
}
