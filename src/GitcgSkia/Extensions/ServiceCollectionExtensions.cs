using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using GitcgSkia.ImageCreators.CardStats.Charts;
using GitcgSkia.ImageCreators.CardStats.Dashboard;
using GitcgSkia.ImageCreators.Deck.GameBackground;
using GitcgSkia.ImageCreators.Deck.Genshincards;
using GitcgSkia.ImageCreators.Deck.Simplest;
using GitcgSkia.ImageCreators.MatchTracking;
using Microsoft.Extensions.DependencyInjection;

namespace GitcgSkia.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddGitcgSkia(
        this IServiceCollection services
    )
    {
        services
            .AddSingleton<ImageCacheService>()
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