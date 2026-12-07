using GitcgNetCord.MainApp.Commands.Autocompletes;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.GatewayHandlers;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure.HealthChecks;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Models;
using GitcgNetCord.MainApp.Modules;
using GitcgNetCord.MainApp.Modules.Feats;
using GitcgNetCord.MainApp.Plugins;
using GitcgNetCord.MainApp.Plugins.DuelAssistant;
using GitcgSkia.Extensions;
using HoyolabHttpClient.Extensions;
using Microsoft.SemanticKernel;
using NetCord;
using NetCord.Gateway;
using NetCord.Hosting.Gateway;
using NetCord.Hosting.Services.ApplicationCommands;
using NetCord.Hosting.Services.ComponentInteractions;
using NetCord.Services.ComponentInteractions;

namespace GitcgNetCord.MainApp.Extensions;

public static class Extensions
{
    public static void AddDiscordBotModules(
        this IHost host
    )
    {
        // Feature modules
        host.AddCardCodeModule();
        host.AddCardSnapshotModule();
        host.AddDuelModule();
        host.AddHoyolabAccountModule();
        host.AddHoyolabGcgModule();
        host.AddServerModule();

        // Utility modules
        host.AddUpdateEmojisModule();
    }

    public static void AddNetCordServices(
        this IServiceCollection services
    )
    {
        // builder.AddDiscordBotLoginOptions();

        services
            .AddDiscordGateway(options => { options.Intents = GatewayIntents.All; })
            .AddApplicationCommands()
            .AddComponentInteractions<ButtonInteraction, ButtonInteractionContext>()
            .AddComponentInteractions<StringMenuInteraction, StringMenuInteractionContext>()
            .AddComponentInteractions<UserMenuInteraction, UserMenuInteractionContext>()
            .AddComponentInteractions<RoleMenuInteraction, RoleMenuInteractionContext>()
            .AddComponentInteractions<MentionableMenuInteraction, MentionableMenuInteractionContext>()
            .AddComponentInteractions<ChannelMenuInteraction, ChannelMenuInteractionContext>()
            .AddComponentInteractions<ModalInteraction, ModalInteractionContext>();

        services
            .AddGatewayHandler<CardCodeGatewayHandler>()
            .AddGatewayHandler<ReplaysGatewayHandler>()
            .AddGatewayHandler<DeckEditorGatewayHandler>()
            .AddGatewayHandler<DuelAssistantGatewayHandler>()
            .AddGatewayHandler<DiscordBotReadyGatewayHandler>();

        services.AddSingleton<DiscordBotHealthTracker>();
        services.AddHealthChecks()
            .AddCheck<DiscordBotHealthCheck>("discord_bot", tags: ["ready"]);

        services
            .AddOptionsWithValidateOnStart<CardCodeModuleOptions>()
            .BindConfiguration(CardCodeModuleOptions.ConfigurationSectionName);
    }

    public static void AddHoyolabServices(
        this IServiceCollection services
    )
    {
        services.AddHoyolabHttpClient();
        services.AddSingleton<HoyolabCardRoleService>();
        services.AddSingleton<HoyolabCardActionService>();
        services.AddSingleton<HoyolabDecoder>();
        services.AddSingleton<HoyolabDeckAccountService>();
        services.AddSingleton<HoyolabGcgBasicInfoService>();
        services.AddSingleton<HoyolabGcgMatchListService>();
    }

    public static void AddAppServices(
        this IServiceCollection services
    )
    {
        services
            .AddOptionsWithValidateOnStart<DuelAssistantOptions>()
            .BindConfiguration(DuelAssistantOptions.ConfigurationSectionName);

        services
            .AddOptionsWithValidateOnStart<MatchTrackingOptions>()
            .BindConfiguration(MatchTrackingOptions.ConfigurationSectionName)
            .ValidateDataAnnotations();

        services.AddScoped<DuelUpdateDeckPlugin>();
        
        services.AddScoped<ActiveHoyolabAccountService>();
        services.AddScoped<DiscordCardCodeChannelService>();
        services.AddScoped<DiscordGuildConfigService>();
        services.AddScoped<DiscordDailyReportService>();
        services.AddScoped<DailyReportDeliveryService>();
        services.AddScoped<DailySnapshotProcessor>();
        services.AddScoped<DiscordUserService>();
        services.AddScoped<HoyolabAccountService>();
        services.AddScoped<CardSnapshotService>();
        services.AddScoped<GameVersionService>();
        services.AddSingleton<MatchWindowDetector>();
        services.AddSingleton<MatchTypeWhitelistFilter>();
        services.AddScoped<TrackedMatchService>();
        services.AddScoped<MatchTrackingDestinationService>();
        services.AddSingleton<IMatchNotificationSender, DiscordMatchNotificationSender>();
        services.AddSingleton<ApplicationEmojiCacheService>();
        services.AddSingleton<BotOperatorAuthorizationService>();
        services.AddScoped<MatchNotificationDeliveryService>();
        services.AddScoped<MatchTrackingProcessor>();
        services.AddScoped<CardSnapshotAutocompleteProvider>();
        services.AddScoped<HoyolabAccountAutocompleteProvider>();
        services.AddScoped<CharacterAutocompleteProvider>();
        services.AddScoped<MatchTypeAutocompleteProvider>();
        services.AddSingleton<ICardStatsCalculator, CardStatsCalculator>();
        services.AddHostedService<VersionSnapshotWorker>();
        services.AddHostedService<DailySnapshotWorker>();
        services.AddHostedService<MatchTrackingWorker>();

        services.AddScoped<DeckEditorPlugin>();

        services.AddGitcgSkia();
        services.AddTransient<DeckImageCreatorCollection>();
        services.AddTransient<CardStatsImageCreatorCollection>();

        services.AddSingleton<DeckEditorContext>();
        services.AddSingleton<GitcgGatewayHandlerContext>();
    }

    public static TBuilder AddOpenAiServices<TBuilder>(
        this TBuilder builder,
        string configurationSectionName = OpenAiOptions.ConfigurationSectionName
    ) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddOpenAiServices(builder.Configuration, configurationSectionName);
        return builder;
    }

    public static IServiceCollection AddOpenAiServices(
        this IServiceCollection services,
        IConfiguration configuration,
        string configurationSectionName = OpenAiOptions.ConfigurationSectionName
    )
    {
        services
            .AddOptionsWithValidateOnStart<OpenAiOptions>()
            .BindConfiguration(configurationSectionName);

        var openAiOptions = configuration
            .GetSection(configurationSectionName)
            .Get<OpenAiOptions>();

        if (openAiOptions is { Enabled: true }
            && !string.IsNullOrWhiteSpace(openAiOptions.ModelId)
            && !string.IsNullOrWhiteSpace(openAiOptions.ApiKey))
        {
            var isUriValid = Uri.TryCreate(
                openAiOptions.EndpointUrl,
                UriKind.Absolute,
                out var endpointUri
            );

            if (isUriValid)
            {
                services.AddOpenAIChatCompletion(
                    modelId: openAiOptions.ModelId,
                    apiKey: openAiOptions.ApiKey,
                    endpoint: endpointUri!
                );
            }
            else
            {
                services.AddOpenAIChatCompletion(
                    modelId: openAiOptions.ModelId,
                    apiKey: openAiOptions.ApiKey
                );
            }
        }

        return services;
    }
}
