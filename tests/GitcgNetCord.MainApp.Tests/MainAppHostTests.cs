using System.Net;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class MainAppHostTests
{
    [Fact]
    public async Task Build_HeadlessDevelopment_StartsAndServesHealthAndDashboardServices()
    {
        var args = new[]
        {
            "--applicationName=GitcgNetCord.MainApp",
            "--environment=Development",
            "--Discord:AllowHeadlessInDevelopment=true"
        };

        await using var app = MainAppHost.Build(
            args,
            configureBuilder: builder =>
            {
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Services.AddDbContext<AppDbContext>(options =>
                    options.UseInMemoryDatabase($"headless-host-{Guid.NewGuid()}")
                );
            },
            useExternalBackingServices: false
        );

        await app.StartAsync();

        try
        {
            using (var scope = app.Services.CreateScope())
            {
                Assert.IsType<HeadlessHoyolabLinkNotifier>(scope.ServiceProvider.GetRequiredService<IHoyolabLinkNotifier>());
                Assert.NotNull(scope.ServiceProvider.GetRequiredService<HoyolabWebAuthCompletionService>());
                Assert.NotNull(scope.ServiceProvider.GetRequiredService<DailySnapshotProcessor>());
                Assert.NotNull(scope.ServiceProvider.GetRequiredService<UserDashboardService>());
            }

            var addresses = app.Services.GetRequiredService<IServer>()
                .Features
                .Get<IServerAddressesFeature>()!
                .Addresses;
            var baseUri = new Uri(addresses.First());

            using var client = new HttpClient { BaseAddress = baseUri };
            var health = await client.GetAsync("/health");
            var alive = await client.GetAsync("/alive");
            var root = await client.GetAsync("/");
            var api = await client.GetAsync("/api/");

            Assert.Equal(HttpStatusCode.OK, health.StatusCode);
            Assert.Equal(HttpStatusCode.OK, alive.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, root.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public async Task ForwardedHeadersOptions_TrustsDockerBridgeProxyHeaders()
    {
        var args = new[]
        {
            "--applicationName=GitcgNetCord.MainApp",
            "--environment=Development",
            "--Discord:AllowHeadlessInDevelopment=true"
        };

        await using var app = MainAppHost.Build(
            args,
            configureBuilder: builder =>
            {
                builder.Services.AddDbContext<AppDbContext>(options =>
                    options.UseInMemoryDatabase($"forwarded-headers-{Guid.NewGuid()}")
                );
            },
            useExternalBackingServices: false
        );

        var options = app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>();
        var middleware = new ForwardedHeadersMiddleware(
            next: _ => Task.CompletedTask,
            loggerFactory: NullLoggerFactory.Instance,
            options: options
        );

        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        context.Connection.RemoteIpAddress = IPAddress.Parse("172.18.0.5");
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.42";
        context.Request.Headers["X-Forwarded-Proto"] = "https";

        await middleware.Invoke(context);

        Assert.Equal("https", context.Request.Scheme);
        Assert.Equal(IPAddress.Parse("203.0.113.42"), context.Connection.RemoteIpAddress);
    }
}
