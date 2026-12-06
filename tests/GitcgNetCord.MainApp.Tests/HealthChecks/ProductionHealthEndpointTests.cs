using System.Net;
using GitcgNetCord.MainApp.Infrastructure.HealthChecks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.HealthChecks;

public class ProductionHealthEndpointTests
{
    private static async Task<(WebApplication App, HttpClient Client, DiscordBotHealthTracker Tracker)> CreateProductionHostAsync(
        Action<IHealthChecksBuilder>? configureAdditionalChecks = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });

        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.AddDefaultHealthChecks();

        var tracker = new DiscordBotHealthTracker();
        builder.Services.AddSingleton(tracker);
        var healthChecks = builder.Services.AddHealthChecks()
            .AddCheck<DiscordBotHealthCheck>("discord_bot", tags: ["ready"]);

        configureAdditionalChecks?.Invoke(healthChecks);

        var app = builder.Build();
        app.UseRequestTimeouts();
        app.MapDefaultEndpoints();

        await app.StartAsync();

        var addresses = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses;
        var baseAddress = new Uri(addresses.Single());

        var handler = new SocketsHttpHandler { AllowAutoRedirect = false };
        var client = new HttpClient(handler) { BaseAddress = baseAddress };

        return (app, client, tracker);
    }

    [Fact]
    public async Task MapDefaultEndpoints_InProduction_ExposesHealthAndAliveOverPlainHttp()
    {
        var (app, client, tracker) = await CreateProductionHostAsync();
        await using var _ = app;
        using var __ = client;

        // Unready initial state -> /health returns 503, /alive returns 200
        var unreadyHealthResponse = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unreadyHealthResponse.StatusCode);
        Assert.False(unreadyHealthResponse.Headers.Contains("Strict-Transport-Security"));

        var aliveWhileConnecting = await client.GetAsync("/alive");
        Assert.Equal(HttpStatusCode.OK, aliveWhileConnecting.StatusCode);
        Assert.Equal("Healthy", await aliveWhileConnecting.Content.ReadAsStringAsync());

        // Ready state -> /health returns 200
        tracker.SetReady("FischlBot#0001", TimeSpan.FromMilliseconds(25));
        var readyHealthResponse = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, readyHealthResponse.StatusCode);
        Assert.Equal("Healthy", await readyHealthResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MapDefaultEndpoints_InProduction_ReflectsDisconnectImmediatelyWithoutCaching()
    {
        var (app, client, tracker) = await CreateProductionHostAsync();
        await using var _ = app;
        using var __ = client;

        tracker.SetReady("FischlBot#0001", TimeSpan.FromMilliseconds(25));
        var readyResponse = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, readyResponse.StatusCode);

        tracker.SetDisconnected();

        var disconnectedResponse = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, disconnectedResponse.StatusCode);

        var aliveResponse = await client.GetAsync("/alive");
        Assert.Equal(HttpStatusCode.OK, aliveResponse.StatusCode);
    }

    [Fact]
    public async Task MapDefaultEndpoints_InProduction_AbortsStalledHealthCheckAtFiveSeconds()
    {
        var observedCancellation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var (app, client, tracker) = await CreateProductionHostAsync(checks =>
        {
            checks.AddAsyncCheck("stalled", async ct =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(30), ct);
                    return HealthCheckResult.Healthy();
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    observedCancellation.TrySetResult();
                    throw;
                }
            });
        });

        await using var _ = app;
        using var __ = client;
        tracker.SetReady("FischlBot#0001", TimeSpan.FromMilliseconds(25));

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        await observedCancellation.Task.WaitAsync(TimeSpan.FromSeconds(2));
    }
}
