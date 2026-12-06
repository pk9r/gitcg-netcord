using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NetCord;
using NetCord.Gateway;
using NetCord.Services;

namespace GitcgNetCord.MainApp.Infrastructure;

/// <summary>
/// Resolves and evaluates bot operator authorization across application owners,
/// Discord team members, configured user IDs, and the configured developer role.
/// </summary>
public class BotOperatorAuthorizationService
{
    public const ulong DefaultDevRoleId = 1236343128336629780;

    private readonly IConfiguration _configuration;
    private readonly ILogger<BotOperatorAuthorizationService> _logger;
    private readonly Func<CancellationToken, Task<Application>> _getApplicationAsync;
    private readonly SemaphoreSlim _appLock = new(1, 1);
    private HashSet<ulong>? _cachedAppOperatorIds;

    public BotOperatorAuthorizationService(
        GatewayClient client,
        IConfiguration configuration,
        ILogger<BotOperatorAuthorizationService> logger
    )
        : this(
            configuration,
            logger,
            async ct => await client.Rest.GetCurrentApplicationAsync(cancellationToken: ct)
        )
    {
    }

    internal BotOperatorAuthorizationService(
        IConfiguration configuration,
        ILogger<BotOperatorAuthorizationService> logger,
        Func<CancellationToken, Task<Application>> getApplicationAsync
    )
    {
        _configuration = configuration;
        _logger = logger;
        _getApplicationAsync = getApplicationAsync;
    }

    public async ValueTask<PreconditionResult> AuthorizeAsync(
        ulong userId,
        IReadOnlyCollection<ulong>? guildRoleIds,
        CancellationToken cancellationToken = default
    )
    {
        var devRoleId = ParseDevRoleId(_configuration);
        var configuredUserIds = ParseOperatorUserIds(_configuration);
        var appOperatorIds = await GetApplicationOperatorIdsAsync(cancellationToken);

        return EvaluateAuthorization(
            userId,
            guildRoleIds,
            devRoleId,
            configuredUserIds,
            appOperatorIds
        );
    }

    private async ValueTask<IReadOnlySet<ulong>> GetApplicationOperatorIdsAsync(CancellationToken cancellationToken)
    {
        if (_cachedAppOperatorIds != null)
            return _cachedAppOperatorIds;

        await _appLock.WaitAsync(cancellationToken);
        try
        {
            if (_cachedAppOperatorIds != null)
                return _cachedAppOperatorIds;

            var app = await _getApplicationAsync(cancellationToken);
            _cachedAppOperatorIds = ExtractApplicationOperatorIds(
                app.Owner?.Id,
                app.Team?.OwnerId,
                app.Team?.Users.Select(u => (u.Id, u.MembershipState))
            );
            return _cachedAppOperatorIds;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to resolve Discord application owner information for operator authorization.");
            return new HashSet<ulong>();
        }
        finally
        {
            _appLock.Release();
        }
    }

    internal static HashSet<ulong> ExtractApplicationOperatorIds(
        ulong? ownerId,
        ulong? teamOwnerId,
        IEnumerable<(ulong UserId, MembershipState State)>? teamMembers
    )
    {
        var ids = new HashSet<ulong>();
        if (ownerId is > 0)
            ids.Add(ownerId.Value);

        if (teamOwnerId is > 0)
            ids.Add(teamOwnerId.Value);

        if (teamMembers != null)
        {
            foreach (var (memberId, state) in teamMembers)
            {
                if (memberId > 0 && state == MembershipState.Accepted)
                    ids.Add(memberId);
            }
        }

        return ids;
    }

    internal static ulong? ParseDevRoleId(IConfiguration? configuration)
    {
        if (configuration == null)
            return DefaultDevRoleId;

        var raw = configuration["Discord:DevRoleId"];
        if (string.IsNullOrWhiteSpace(raw))
            return DefaultDevRoleId;

        return ulong.TryParse(raw.Trim(), out var parsed) ? parsed : DefaultDevRoleId;
    }

    internal static HashSet<ulong> ParseOperatorUserIds(IConfiguration? configuration)
    {
        var result = new HashSet<ulong>();
        if (configuration == null)
            return result;

        var section = configuration.GetSection("Discord:OperatorUserIds");
        foreach (var child in section.GetChildren())
        {
            if (ulong.TryParse(child.Value?.Trim(), out var id) && id > 0)
                result.Add(id);
        }

        var raw = section.Value;
        if (!string.IsNullOrWhiteSpace(raw))
        {
            foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (ulong.TryParse(part, out var id) && id > 0)
                    result.Add(id);
            }
        }

        return result;
    }

    internal static PreconditionResult EvaluateAuthorization(
        ulong userId,
        IReadOnlyCollection<ulong>? guildRoleIds,
        ulong? devRoleId,
        IReadOnlySet<ulong> configuredOperatorUserIds,
        IReadOnlySet<ulong> applicationOperatorUserIds
    )
    {
        if (applicationOperatorUserIds.Contains(userId) || configuredOperatorUserIds.Contains(userId))
            return PreconditionResult.Success;

        if (devRoleId is > 0 && guildRoleIds != null && guildRoleIds.Contains(devRoleId.Value))
            return PreconditionResult.Success;

        return PreconditionResult.Fail(
            "You are not authorized to run this command. Only the Discord application owner or configured bot operators can update emojis."
        );
    }
}
