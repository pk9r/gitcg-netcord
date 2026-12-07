using GitcgNetCord.Core.Enums;

namespace GitcgNetCord.Core.Entities;

public class DiscordCardCodeChannel
{
    public ulong Id { get; set; }

    public ulong GuildId { get; set; }

    public SharingDecodeType SharingDecodeType { get; set; } = 
        SharingDecodeType.ImageGameBackground;
}