namespace GitcgNetCord.Core.Entities;

public class DiscordMatchTrackingChannel
{
    public ulong Id { get; set; }
    public ulong GuildId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
