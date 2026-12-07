using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NetCord;
using NetCord.Services;

namespace GitcgNetCord.MainApp.Commands.Preconditions;

public class RequireDevRoleAttribute<TContext>
    : PreconditionAttribute<TContext>
    where TContext : IUserContext
{
    public override async ValueTask<PreconditionResult>
        EnsureCanExecuteAsync(
            TContext context,
            IServiceProvider? serviceProvider
        )
    {
        var guildRoleIds = (context.User as GuildUser)?.RoleIds;

        var authService = serviceProvider?.GetService<BotOperatorAuthorizationService>();
        if (authService != null)
        {
            return await authService.AuthorizeAsync(context.User.Id, guildRoleIds);
        }

        var configuration = serviceProvider?.GetService<IConfiguration>();
        var devRoleId = BotOperatorAuthorizationService.ParseDevRoleId(configuration);
        var configuredOperators = BotOperatorAuthorizationService.ParseOperatorUserIds(configuration);

        return BotOperatorAuthorizationService.EvaluateAuthorization(
            context.User.Id,
            guildRoleIds,
            devRoleId,
            configuredOperators,
            new HashSet<ulong>()
        );
    }
}
