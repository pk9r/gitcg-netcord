using GitcgSharp.Shared.DeckScanning;
using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using GitcgSkia.DeckScanning;
using GitcgSkia.ImageCreators.CardStats.Charts;
using GitcgSkia.ImageCreators.CardStats.Dashboard;
using GitcgSkia.ImageCreators.Deck.GameBackground;
using GitcgSkia.ImageCreators.Deck.Genshincards;
using GitcgSkia.ImageCreators.Deck.Simplest;
using GitcgSkia.ImageCreators.MatchTracking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GitcgSkia.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddGitcgSkia(
        this IServiceCollection services
    )
    {
        services.AddOptions<DeckImageScannerOptions>();
        services.TryAddSingleton<IDeckImageScanFallback>(NoOpDeckImageScanFallback.Instance);

        services
            .AddSingleton<ImageCacheService>()
            .AddSingleton<CardFingerprintIndexService>()
            .AddSingleton<DeckImageScannerService>()
            .AddSingleton<IDeckImageScannerService>(sp => sp.GetRequiredService<DeckImageScannerService>())
            // .AddSingleton<RolesImageCreator>()
            // .AddTransient<DeckImageCreatorCollection>()
            .AddTransient<SimplestDeckImageCreator>()
            .AddTransient<GameBackgroundDeckImageCreator>()
            .AddTransient<GenshincardsDeckImageCreator>()
            .AddTransient<DashboardCardStatsImageCreator>()
            .AddTransient<ChartsCardStatsImageCreator>()
            .AddTransient<MatchCardImageCreator>()
            .AddTransient<IMatchCardImageCreator>(sp => sp.GetRequiredService<MatchCardImageCreator>())
            .AddTransient<MatchStatsOverviewImageCreator>()
            .AddTransient<IMatchStatsOverviewImageCreator>(sp => sp.GetRequiredService<MatchStatsOverviewImageCreator>())
            ;

        return services;
    }
}