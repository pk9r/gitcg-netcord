namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder.Persistence;

public class MatchRecord
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string GameVersion { get; set; } = string.Empty;
    public string RngMode { get; set; } = "External";
    public long? Seed { get; set; }
    public string Status { get; set; } = "InProgress";

    public string Player1Name { get; set; } = "Player 1";
    public string Player2Name { get; set; } = "Player 2";
    public List<int> Player1RoleCardIds { get; set; } = [];
    public List<int> Player2RoleCardIds { get; set; } = [];
    public List<int> Player1DeckCardIds { get; set; } = [];
    public List<int> Player2DeckCardIds { get; set; } = [];
    public string? Player1SharingCode { get; set; }
    public string? Player2SharingCode { get; set; }

    public string? WinnerSide { get; set; }
    public string? EndReason { get; set; }
    public int TotalRounds { get; set; }
    public bool IsPartialInfo { get; set; }

    public string CommandsJson { get; set; } = "[]";

    /// <summary>
    /// Explicit optimistic concurrency token compatible with both PostgreSQL and EF Core InMemory.
    /// </summary>
    public int ConcurrencyVersion { get; set; } = 1;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<MatchRecordEvent> Events { get; set; } = [];
}

public class MatchRecordEvent
{
    public Guid Id { get; set; }
    public Guid MatchRecordId { get; set; }
    public int Sequence { get; set; }
    public int SourceCommandSeq { get; set; }
    public int Round { get; set; }
    public string Phase { get; set; } = string.Empty;
    public string? PlayerSide { get; set; }
    public string EventType { get; set; } = string.Empty;
    public int? PrimaryCardId { get; set; }
    public string? ReactionType { get; set; }
    public int? TargetCharacterCardId { get; set; }
    public int? DamageAmount { get; set; }
    public string PayloadJson { get; set; } = "{}";

    public MatchRecord MatchRecord { get; set; } = null!;
}
