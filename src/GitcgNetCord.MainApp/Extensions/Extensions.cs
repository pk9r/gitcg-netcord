using System.Net;
using System.Threading.RateLimiting;
using GitcgNetCord.MainApp.Commands.Autocompletes;
using GitcgNetCord.Core.Configuration;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.GatewayHandlers;
using GitcgNetCord.Core.Infrastructure;
using GitcgEngine.Cards;
using GitcgEngine.Cards.Packs;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder.Persistence;
using GitcgNetCord.MainApp.Infrastructure.HealthChecks;
using GitcgNetCord.MainApp.Infrastructure.DeckScanning;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgNetCord.Core.Models;
using GitcgNetCord.MainApp.Models;
using GitcgNetCord.MainApp.Modules;
using GitcgNetCord.MainApp.Modules.Feats;
using GitcgNetCord.MainApp.Plugins;
using GitcgNetCord.MainApp.Plugins.DuelAssistant;
using GitcgSharp.Shared.DeckScanning;
using GitcgSkia.Extensions;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Extensions;
using HoyolabHttpClient.Responses.GameRecordCard;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using NetCord;
using NetCord.Gateway;
using NetCord.Rest;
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
        host.AddDashboardModule();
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

        services.TryAddSingleton(sp => sp.GetRequiredService<GatewayClient>().Rest);

        services.AddSingleton<DiscordBotHealthTracker>();
        services.AddHealthChecks()
            .AddCheck<DiscordBotHealthCheck>("discord_bot", tags: ["ready"]);

        services
            .AddOptionsWithValidateOnStart<CardCodeModuleOptions>()
            .BindConfiguration(CardCodeModuleOptions.ConfigurationSectionName);
    }

    public static void AddHoyolabServices(
        this IServiceCollection services,
        IHostEnvironment? environment = null
    )
    {
        if (environment is not null)
        {
            services.AddHoyolabCoreServices(environment);
        }
        else
        {
            services.AddHoyolabCoreServices();
        }

        services.AddSingleton<HoyolabDecoder>();
    }

    public static void AddAppServices(
        this IServiceCollection services,
        bool isHeadless = false
    )
    {
        services
            .AddOptionsWithValidateOnStart<DuelAssistantOptions>()
            .BindConfiguration(DuelAssistantOptions.ConfigurationSectionName);

        services
            .AddOptionsWithValidateOnStart<HoyolabWebAuthOptions>()
            .BindConfiguration(HoyolabWebAuthOptions.ConfigurationSectionName)
            .ValidateDataAnnotations();

        services.AddScoped<DuelUpdateDeckPlugin>();
        
        services.AddScoped<ActiveHoyolabAccountService>();
        services.AddScoped<DiscordCardCodeChannelService>();
        services.AddScoped<DiscordGuildConfigService>();
        services.AddScoped<DiscordUserService>();
        services.AddScoped<HoyolabAccountService>();
        services.AddScoped<HoyolabWebAuthSessionStore>();
        if (isHeadless)
        {
            services.AddScoped<IHoyolabLinkNotifier, HeadlessHoyolabLinkNotifier>();
        }
        else
        {
            services.AddScoped<IHoyolabLinkNotifier, DiscordHoyolabLinkNotifier>();
        }
        services.AddScoped<HoyolabWebAuthCompletionService>();
        services.AddScoped<HoyolabWebAuthWorkflowService>();
        services.AddScoped<GameVersionService>();
        services.AddScoped<UserDashboardService>();
        services.AddDailyReportCoreServices();
        services.AddMatchTrackingCoreServices();
        if (isHeadless)
        {
            services.AddHeadlessDailyReportCoreServices();
            services.Replace(ServiceDescriptor.Singleton<IMatchNotificationSender, HeadlessMatchNotificationSender>());
            services.AddSingleton(sp => new BotOperatorAuthorizationService(
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<ILogger<BotOperatorAuthorizationService>>(),
                _ => throw new InvalidOperationException("Discord gateway is disabled in headless development mode.")
            ));
        }
        else
        {
            services.AddSingleton<BotOperatorAuthorizationService>();
        }
        services.AddScoped<CardSnapshotAutocompleteProvider>();
        services.AddScoped<HoyolabAccountAutocompleteProvider>();
        services.AddScoped<CharacterAutocompleteProvider>();
        services.AddScoped<MatchTypeAutocompleteProvider>();
        services.AddHostedService<VersionSnapshotWorker>();
        services.AddHostedService<DailySnapshotWorker>();
        services.AddHostedService<MatchNotificationConsumerWorker>();

        if (!isHeadless)
        {
            services.AddScoped<DeckEditorPlugin>();
        }

        services.AddGitcgSkia();
        services
            .AddOptions<DeckImageScannerOptions>()
            .BindConfiguration(DeckImageScannerOptions.ConfigurationSectionName);
        services.AddHttpClient(DeckImageAttachmentDownloader.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddSingleton<DeckImageAttachmentDownloader>();
        services.AddSingleton<IDeckCardCatalogProvider, HoyolabDeckCatalogProvider>();
        services.AddSingleton<IDeckCodeEncoder, HoyolabDeckCodeEncoder>();
        services.AddHostedService<DeckFingerprintWarmupWorker>();
        services.AddTransient<DeckImageCreatorCollection>();
        services.AddTransient<CardStatsImageCreatorCollection>();

        services.AddSingleton<DeckEditorContext>();
        services.AddSingleton<GitcgGatewayHandlerContext>();
    }

    public static IServiceCollection AddMatchRecorderServices(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services
            .AddOptionsWithValidateOnStart<MatchRecorderOptions>()
            .BindConfiguration(MatchRecorderOptions.ConfigurationSectionName)
            .ValidateDataAnnotations();

        var enabled = configuration.GetValue<bool>($"{MatchRecorderOptions.ConfigurationSectionName}:Enabled");
        if (enabled)
        {
            services.AddSingleton(_ => MvpCurrentPack.CreateRegistry());
            services.AddScoped<MatchRecordService>();
            services.AddScoped<IGameVersionProvider, GameVersionProvider>();
            services.AddScoped<MatchRecorderOperatorAuthService>();
            services.AddScoped<MatchDeckImportService>();
            services.AddScoped<MatchRecorderLocalization>();
            services.AddScoped<MatchDraftState>();
        }

        return services;
    }

    public static IServiceCollection AddForwardedHeadersConfiguration(
        this IServiceCollection services
    )
    {
        services
            .AddOptionsWithValidateOnStart<ForwardedProxyOptions>()
            .BindConfiguration(ForwardedProxyOptions.ConfigurationSectionName)
            .ValidateDataAnnotations();

        services
            .AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ForwardedProxyOptions>>((options, proxyOptions) =>
                ConfigureForwardedHeaders(options, proxyOptions.Value)
            );

        return services;
    }

    private static void ConfigureForwardedHeaders(
        ForwardedHeadersOptions options,
        ForwardedProxyOptions proxyOptions
    )
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = proxyOptions.ForwardLimit;

        // Preserve ASP.NET Core default loopback entries in KnownIPNetworks and KnownProxies.
        if (proxyOptions.TrustPrivateNetworks)
        {
            AddUniqueItems(options.KnownIPNetworks, ForwardedProxyOptions.DefaultPrivateNetworks);
        }

        AddUniqueItems(options.KnownIPNetworks, ParseIpNetworks(proxyOptions.KnownIPNetworks));
        AddUniqueItems(options.KnownProxies, ParseIpAddresses(proxyOptions.KnownProxies));
    }

    private static IEnumerable<System.Net.IPNetwork> ParseIpNetworks(IEnumerable<string>? cidrs)
    {
        if (cidrs is null)
        {
            yield break;
        }

        foreach (var cidr in cidrs)
        {
            if (System.Net.IPNetwork.TryParse(cidr?.Trim(), out var network))
            {
                yield return network;
            }
        }
    }

    private static IEnumerable<IPAddress> ParseIpAddresses(IEnumerable<string>? proxyIps)
    {
        if (proxyIps is null)
        {
            yield break;
        }

        foreach (var proxyIp in proxyIps)
        {
            if (IPAddress.TryParse(proxyIp?.Trim(), out var address))
            {
                yield return address;
            }
        }
    }

    private static void AddUniqueItems<T>(IList<T> target, IEnumerable<T> items)
    {
        foreach (var item in items)
        {
            if (!target.Contains(item))
            {
                target.Add(item);
            }
        }
    }

    public static IServiceCollection AddHoyolabWebAuthRateLimiter(
        this IServiceCollection services
    )
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("hoyolab-web-auth", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }
                )
            );
            options.AddPolicy("razor-components", httpContext =>
                httpContext.Request.Path.StartsWithSegments("/matches", StringComparison.OrdinalIgnoreCase)
                    ? RateLimitPartition.GetNoLimiter("match-recorder")
                    : RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 20,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                            AutoReplenishment = true
                        }
                    )
            );
        });

        return services;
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
