using System;
using System.Net.Http;
using HoyolabHttpClient.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace HoyolabHttpClient.Extensions;

public static class Extensions
{
    public static void AddHoyolabHttpClient(
        this IServiceCollection services
    )
        => AddHoyolabHttpClient(services, isProduction: true);

    public static void AddHoyolabHttpClient(
        this IServiceCollection services,
        bool isProduction
    )
    {
        services
            .AddOptionsWithValidateOnStart<HoyolabHttpClientOptions>()
            .BindConfiguration(HoyolabHttpClientOptions.ConfigurationSectionName);

        services
            .AddOptions<HoyolabMockOptions>()
            .BindConfiguration(HoyolabMockOptions.ConfigurationSectionName);

        var namedBuilder = services.AddHttpClient("HoyolabHttpClient")
            .ConfigurePrimaryHttpMessageHandler(ConfigureHandler);

        var typedBuilder = services.AddHttpClient<HoyolabHttpClientService>()
            .ConfigurePrimaryHttpMessageHandler(ConfigureHandler);

        if (!isProduction)
        {
            namedBuilder.AddHttpMessageHandler(sp => new MockHoyolabDelegatingHandler(
                sp.GetRequiredService<IOptions<HoyolabMockOptions>>(),
                isProduction
            ));

            typedBuilder.AddHttpMessageHandler(sp => new MockHoyolabDelegatingHandler(
                sp.GetRequiredService<IOptions<HoyolabMockOptions>>(),
                isProduction
            ));
        }
    }

    private static HttpMessageHandler ConfigureHandler(
        IServiceProvider serviceProvider
    )
    {
        var httpMessageHandler = new HttpClientHandler
        {
            UseCookies = false //
        };
        
        return httpMessageHandler;
    }
}