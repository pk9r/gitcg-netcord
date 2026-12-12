using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using HoyolabHttpClient.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GitcgNetCord.Core.Extensions;

public static class CoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers shared HoYoLAB API wrapper services.
    /// </summary>
    public static IServiceCollection AddHoyolabCoreServices(this IServiceCollection services)
    {
        services.AddHoyolabHttpClient();
        services.AddSingleton<HoyolabCardRoleService>();
        services.AddSingleton<HoyolabCardActionService>();
        services.AddSingleton<HoyolabDeckAccountService>();
        services.AddSingleton<HoyolabGcgBasicInfoService>();
        services.AddSingleton<HoyolabGcgMatchListService>();
        return services;
    }

    /// <summary>
    /// Registers shared TCG match tracking domain, repository, and notification delivery services.
    /// </summary>
    public static IServiceCollection AddMatchTrackingCoreServices(this IServiceCollection services)
    {
        services
            .AddOptionsWithValidateOnStart<MatchTrackingOptions>()
            .BindConfiguration(MatchTrackingOptions.ConfigurationSectionName)
            .ValidateDataAnnotations();

        services.AddSingleton<MatchWindowDetector>();
        services.AddSingleton<MatchTypeWhitelistFilter>();
        services.AddScoped<TrackedMatchService>();
        services.AddScoped<MatchTrackingDestinationService>();
        services.TryAddSingleton<ApplicationEmojiCacheService>();
        services.AddSingleton<IMatchNotificationSender, DiscordMatchNotificationSender>();
        services.AddScoped<MatchNotificationDeliveryService>();
        services.AddScoped<MatchTrackingProcessor>();
        return services;
    }

    /// <summary>
    /// Registers shared card snapshot, stats calculation, and daily report delivery services.
    /// </summary>
    public static IServiceCollection AddDailyReportCoreServices(this IServiceCollection services)
    {
        services.TryAddScoped<CardSnapshotService>();
        services.TryAddScoped<DiscordDailyReportService>();
        services.TryAddSingleton<ICardStatsCalculator, CardStatsCalculator>();
        services.TryAddSingleton<ApplicationEmojiCacheService>();
        services.TryAddScoped<DailyReportDeliveryService>();
        services.TryAddScoped<DailySnapshotProcessor>();
        return services;
    }
}
