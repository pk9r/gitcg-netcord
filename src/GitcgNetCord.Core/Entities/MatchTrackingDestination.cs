using GitcgNetCord.Core.Enums;

namespace GitcgNetCord.Core.Entities;

public class MatchTrackingDestination
{
    public int Id { get; set; }
    public ulong DestinationId { get; set; }
    public ulong GuildId { get; set; }
    public ulong DiscordUserId { get; set; }
    public Guid? HoyolabAccountId { get; set; }
    public HoyolabAccount? HoyolabAccount { get; set; }
    public MatchTrackingDestinationType DestinationType { get; set; } = MatchTrackingDestinationType.DirectMessage;
    public bool IsEnabled { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
}
