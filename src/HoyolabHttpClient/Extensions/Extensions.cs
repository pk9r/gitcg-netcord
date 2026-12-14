using System;
using System.Collections.Generic;
using System.Net.Http;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Mock;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HoyolabHttpClient.Extensions;

public static class Extensions
{
    public static void AddHoyolabHttpClient(
        this IServiceCollection services
    )
    {
        services
            .AddOptionsWithValidateOnStart<HoyolabHttpClientOptions>()
            .BindConfiguration(HoyolabHttpClientOptions.ConfigurationSectionName);

        services
            .AddOptionsWithValidateOnStart<HoyolabMockOptions>()
            .BindConfiguration(HoyolabMockOptions.ConfigurationSectionName);

        services.AddHttpClient("HoyolabHttpClient")
            .ConfigurePrimaryHttpMessageHandler(ConfigureHandler)
            .ConfigureAdditionalHttpMessageHandlers(ConfigureMockHandler);

        services.AddHttpClient<HoyolabHttpClientService>()
            .ConfigurePrimaryHttpMessageHandler(ConfigureHandler)
            .ConfigureAdditionalHttpMessageHandlers(ConfigureMockHandler);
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

    private static void ConfigureMockHandler(
        IList<DelegatingHandler> handlers,
        IServiceProvider serviceProvider
    )
    {
        var hostEnvironment = serviceProvider.GetService<IHostEnvironment>();
        if (hostEnvironment is null || hostEnvironment.IsProduction())
        {
            return;
        }

        var mockOptions = serviceProvider.GetService<IOptions<HoyolabMockOptions>>();
        if (mockOptions?.Value.Enabled == true)
        {
            var logger = serviceProvider.GetService<ILogger<MockHoyolabDelegatingHandler>>();
            handlers.Add(new MockHoyolabDelegatingHandler(mockOptions, hostEnvironment, logger));
        }
    }
}