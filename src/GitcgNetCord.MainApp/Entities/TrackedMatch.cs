namespace GitcgNetCord.MainApp.Entities;

public class TrackedMatch
{
    public Guid Id { get; set; }
    public Guid? HoyolabAccountId { get; set; }
    public ulong DiscordUserId { get; set; }

    public string GameId { get; set; } = string.Empty;
    public string MatchType { get; set; } = string.Empty;
    public DateTimeOffset MatchTimeUtc { get; set; }
    public bool IsWin { get; set; }

    public string SelfName { get; set; } = string.Empty;
    public string OppositeName { get; set; } = string.Empty;

    public List<int> SelfLineupCardIds { get; set; } = [];
    public List<int> OppositeLineupCardIds { get; set; } = [];

    public bool IsWhitelistedMode { get; set; }
    public bool IsStatsIncluded { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public HoyolabAccount? HoyolabAccount { get; set; }
}
