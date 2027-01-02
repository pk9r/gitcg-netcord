using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.Core.Localization;
using HoyolabHttpClient.Extensions;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GitcgNetCord.Core.Extensions;

public static class CoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers shared bot localization catalog and HybridCache-backed locale resolver.
    /// </summary>
    public static IServiceCollection AddBotLocalizationCoreServices(this IServiceCollection services)
    {
        services.TryAddSingleton<IBotLocalizer, JsonBotLocalizer>();
        services.TryAddScoped<IBotLocaleResolver, BotLocaleResolver>();
        return services;
    }

    /// <summary>
    /// Registers shared HoYoLAB API wrapper services.
    /// </summary>
    public static IServiceCollection AddHoyolabCoreServices(this IServiceCollection services)
        => AddHoyolabCoreServices(services, isProduction: true);

    /// <summary>
    /// Registers shared HoYoLAB API wrapper services with environment-gated mock support.
    /// </summary>
    public static IServiceCollection AddHoyolabCoreServices(
        this IServiceCollection services,
        IHostEnvironment environment
    )
    {
        ArgumentNullException.ThrowIfNull(environment);
        return AddHoyolabCoreServices(services, environment.IsProduction());
    }

    private static IServiceCollection AddHoyolabCoreServices(
        this IServiceCollection services,
        bool isProduction
    )
    {
        services.AddHoyolabHttpClient(isProduction);
        services.AddSingleton<HoyolabCardRoleService>();
        services.AddSingleton<HoyolabCardActionService>();
        services.AddSingleton<HoyolabDeckAccountService>();
        services.AddSingleton<HoyolabGcgBasicInfoService>();
        services.AddSingleton<HoyolabGcgMatchListService>();
        return services;
    }

    /// <summary>
    /// Registers HoYoLAB match-polling, detection, and <see cref="Entities.TrackedMatch"/> persistence services without Discord or Skia dependencies.
    /// </summary>
    public static IServiceCollection AddMatchTrackingPollingCoreServices(this IServiceCollection services)
    {
        services
            .AddOptionsWithValidateOnStart<MatchTrackingOptions>()
            .BindConfiguration(MatchTrackingOptions.ConfigurationSectionName)
            .ValidateDataAnnotations();

        services.AddSingleton<MatchWindowDetector>();
        services.AddSingleton<MatchTypeWhitelistFilter>();
        services.AddScoped<TrackedMatchService>();
        services.AddScoped<MatchTrackingProcessor>();
        return services;
    }

    /// <summary>
    /// Registers Discord match-notification delivery services and the in-process <see cref="DirectMatchNotificationDispatcher"/>.
    /// </summary>
    public static IServiceCollection AddMatchTrackingDeliveryCoreServices(this IServiceCollection services)
    {
        services.AddBotLocalizationCoreServices();
        services.AddScoped<MatchTrackingDestinationService>();
        services.TryAddSingleton<ApplicationEmojiCacheService>();
        services.TryAddSingleton<IMatchNotificationSender, DiscordMatchNotificationSender>();
        services.AddScoped<MatchNotificationDeliveryService>();
        services.TryAddScoped<IMatchNotificationDispatcher, DirectMatchNotificationDispatcher>();
        return services;
    }

    /// <summary>
    /// Registers Redis Streams event publishing for decoupled match-tracking producers such as <c>GitcgNetCord.MatchTracker</c>.
    /// </summary>
    public static IServiceCollection AddRedisStreamMatchNotificationDispatcher(this IServiceCollection services)
    {
        services.AddScoped<IMatchNotificationDispatcher, RedisStreamMatchNotificationDispatcher>();
        return services;
    }

    /// <summary>
    /// Registers shared TCG match tracking domain, repository, and notification delivery services.
    /// </summary>
    public static IServiceCollection AddMatchTrackingCoreServices(this IServiceCollection services)
    {
        services.AddMatchTrackingPollingCoreServices();
        services.AddMatchTrackingDeliveryCoreServices();
        return services;
    }

    /// <summary>
    /// Registers shared card snapshot, stats calculation, and daily report delivery services.
    /// </summary>
    public static IServiceCollection AddDailyReportCoreServices(this IServiceCollection services)
    {
        services.AddBotLocalizationCoreServices();
        services.TryAddScoped<CardSnapshotService>();
        services.TryAddScoped<DiscordDailyReportService>();
        services.TryAddSingleton<ICardStatsCalculator, CardStatsCalculator>();
        services.TryAddSingleton<ApplicationEmojiCacheService>();
        services.TryAddScoped<DailyReportDeliveryService>();
        services.TryAddScoped<DailySnapshotProcessor>();
        return services;
    }

    /// <summary>
    /// Replaces Discord-backed daily report delivery and emoji caching with headless stubs for development.
    /// </summary>
    public static IServiceCollection AddHeadlessDailyReportCoreServices(this IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Scoped(sp => new DailyReportDeliveryService(
            sp.GetRequiredService<AppDbContext>(),
            sp.GetRequiredService<DiscordDailyReportService>(),
            sp.GetRequiredService<ICardStatsCalculator>(),
            null,
            sp.GetRequiredService<ILogger<DailyReportDeliveryService>>(),
            sp.GetService<HybridCache>(),
            sp.GetService<ApplicationEmojiCacheService>(),
            sp.GetService<IBotLocaleResolver>(),
            sp.GetService<IBotLocalizer>()
        )));
        services.Replace(ServiceDescriptor.Singleton(sp => new ApplicationEmojiCacheService(
            sp.GetRequiredService<HybridCache>(),
            sp.GetRequiredService<ILogger<ApplicationEmojiCacheService>>(),
            _ => Task.FromResult(new Dictionary<string, string>()),
            sp.GetService<HoyolabCardRoleService>()
        )));
        return services;
    }
}
