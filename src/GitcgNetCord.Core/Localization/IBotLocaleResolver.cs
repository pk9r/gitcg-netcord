namespace GitcgNetCord.Core.Localization;

public interface IBotLocaleResolver
{
    Task<string> ResolveInteractionAsync(
        ulong userId,
        ulong? guildId,
        string? interactionLocale,
        CancellationToken cancellationToken = default
    );

    Task<string> ResolveGatewayAsync(
        ulong userId,
        ulong? guildId,
        CancellationToken cancellationToken = default
    );

    Task<string> ResolveDeliveryAsync(
        ulong userId,
        ulong guildId,
        bool isSharedChannel,
        CancellationToken cancellationToken = default
    );

    Task<string?> GetUserPreferenceAsync(ulong userId, CancellationToken cancellationToken = default);

    Task<string?> GetGuildDefaultAsync(ulong guildId, CancellationToken cancellationToken = default);

    ValueTask InvalidateUserAsync(ulong userId, CancellationToken cancellationToken = default);

    ValueTask InvalidateGuildAsync(ulong guildId, CancellationToken cancellationToken = default);
}
