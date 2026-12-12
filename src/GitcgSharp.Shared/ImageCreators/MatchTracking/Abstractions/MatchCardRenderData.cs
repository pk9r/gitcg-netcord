namespace GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;

public record MatchCardCharacterItem(
    int CardId,
    string Name,
    string IconUrl
);

public record MatchCardRenderData(
    string MatchType,
    bool IsWin,
    string SelfName,
    string OppositeName,
    IReadOnlyList<MatchCardCharacterItem> SelfLineup,
    IReadOnlyList<MatchCardCharacterItem> OppositeLineup,
    string TimestampText,
    string Uid,
    bool IsStatsIncluded,
    bool IsWhitelistedMode
);
