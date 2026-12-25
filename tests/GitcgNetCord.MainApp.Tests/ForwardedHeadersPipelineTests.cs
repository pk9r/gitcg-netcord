using System.Net;
using System.Net.Http.Json;
using GitcgNetCord.MainApp.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class ForwardedHeadersPipelineTests
{
    private sealed record ProbeResponse(string? RemoteIp, bool IsHttps, string Scheme);

    private static async Task<(WebApplication App, HttpClient Client)> CreatePipelineHostAsync(
        Dictionary<string, string?>? configValues,
        string simulatedProxyIpHeader = "X-Test-Proxy-Ip"
    )
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });

        builder.WebHost.UseUrls("http://127.0.0.1:0");

        if (configValues is { Count: > 0 })
        {
            builder.Configuration.AddInMemoryCollection(configValues);
        }

        builder.Services.AddForwardedHeadersConfiguration();
        builder.Services.AddHoyolabWebAuthRateLimiter();

        var app = builder.Build();

        // Simulate the downstream TCP peer IP before UseForwardedHeaders() runs.
        app.Use(async (context, next) =>
        {
            if (context.Request.Headers.TryGetValue(simulatedProxyIpHeader, out var rawProxyIp)
                && IPAddress.TryParse(rawProxyIp.ToString(), out var proxyIp))
            {
                context.Connection.RemoteIpAddress = proxyIp;
            }

            await next(context);
        });

        app.UseForwardedHeaders();
        app.UseRateLimiter();

        app.MapGet("/auth/hoyolab-probe", (HttpContext context) =>
                Results.Ok(new ProbeResponse(
                    context.Connection.RemoteIpAddress?.ToString(),
                    context.Request.IsHttps,
                    context.Request.Scheme
                ))
            )
            .RequireRateLimiting("hoyolab-web-auth");

        await app.StartAsync();

        var addresses = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!
            .Addresses;
        var baseAddress = new Uri(addresses.Single());

        var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false })
        {
            BaseAddress = baseAddress
        };

        return (app, client);
    }

    private static HttpRequestMessage CreateProxiedRequest(
        string proxyIp,
        string? forwardedFor,
        string? forwardedProto = "https"
    )
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/auth/hoyolab-probe");
        request.Headers.Add("X-Test-Proxy-Ip", proxyIp);

        if (forwardedFor is not null)
        {
            request.Headers.Add("X-Forwarded-For", forwardedFor);
        }

        if (forwardedProto is not null)
        {
            request.Headers.Add("X-Forwarded-Proto", forwardedProto);
        }

        return request;
    }

    [Fact]
    public async Task DockerBridgeProxy_IsolatesRateLimitBucketsPerClientIpAndPreservesHttpsScheme()
    {
        var (app, client) = await CreatePipelineHostAsync(configValues: null);
        await using var _ = app;
        using var __ = client;

        // 20 requests from Client A through Docker bridge proxy 172.18.0.2 should all succeed.
        for (var i = 0; i < 20; i++)
        {
            using var req = CreateProxiedRequest("172.18.0.2", "198.51.100.10", "https");
            using var res = await client.SendAsync(req);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);

            if (i == 0)
            {
                var payload = await res.Content.ReadFromJsonAsync<ProbeResponse>();
                Assert.NotNull(payload);
                Assert.Equal("198.51.100.10", payload.RemoteIp);
                Assert.True(payload.IsHttps);
                Assert.Equal("https", payload.Scheme);
            }
        }

        // 21st request from Client A hits the 20 req/min rate limit.
        using (var throttledReq = CreateProxiedRequest("172.18.0.2", "198.51.100.10", "https"))
        using (var throttledRes = await client.SendAsync(throttledReq))
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, throttledRes.StatusCode);
        }

        // Client B through the SAME Docker proxy 172.18.0.2 has its own bucket and succeeds.
        using (var clientBReq = CreateProxiedRequest("172.18.0.2", "198.51.100.20", "https"))
        using (var clientBRes = await client.SendAsync(clientBReq))
        {
            Assert.Equal(HttpStatusCode.OK, clientBRes.StatusCode);
            var payload = await clientBRes.Content.ReadFromJsonAsync<ProbeResponse>();
            Assert.NotNull(payload);
            Assert.Equal("198.51.100.20", payload.RemoteIp);
            Assert.True(payload.IsHttps);
        }
    }

    [Fact]
    public async Task UntrustedPublicProxy_HeadersAreIgnored()
    {
        var (app, client) = await CreatePipelineHostAsync(configValues: null);
        await using var _ = app;
        using var __ = client;

        using var req = CreateProxiedRequest("203.0.113.10", "198.51.100.99", "https");
        using var res = await client.SendAsync(req);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var payload = await res.Content.ReadFromJsonAsync<ProbeResponse>();
        Assert.NotNull(payload);
        Assert.Equal("203.0.113.10", payload.RemoteIp);
        Assert.False(payload.IsHttps);
        Assert.Equal("http", payload.Scheme);
    }

    [Fact]
    public async Task StrictAllowlistMode_IgnoresUnlistedPrivateProxiesUnlessExplicitlyAllowed()
    {
        var (app, client) = await CreatePipelineHostAsync(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:TrustPrivateNetworks"] = "false",
            ["ForwardedHeaders:KnownProxies:0"] = "172.18.0.2",
            ["ForwardedHeaders:KnownIPNetworks:0"] = "10.50.0.0/16"
        });
        await using var _ = app;
        using var __ = client;

        // Explicitly allowed proxy IP -> headers accepted.
        using (var allowedIpReq = CreateProxiedRequest("172.18.0.2", "198.51.100.11", "https"))
        using (var allowedIpRes = await client.SendAsync(allowedIpReq))
        {
            Assert.Equal(HttpStatusCode.OK, allowedIpRes.StatusCode);
            var payload = await allowedIpRes.Content.ReadFromJsonAsync<ProbeResponse>();
            Assert.Equal("198.51.100.11", payload?.RemoteIp);
            Assert.True(payload?.IsHttps);
        }

        // Explicitly allowed CIDR -> headers accepted.
        using (var allowedCidrReq = CreateProxiedRequest("10.50.1.9", "198.51.100.12", "https"))
        using (var allowedCidrRes = await client.SendAsync(allowedCidrReq))
        {
            Assert.Equal(HttpStatusCode.OK, allowedCidrRes.StatusCode);
            var payload = await allowedCidrRes.Content.ReadFromJsonAsync<ProbeResponse>();
            Assert.Equal("198.51.100.12", payload?.RemoteIp);
            Assert.True(payload?.IsHttps);
        }

        // Unlisted private IP -> headers ignored in strict allowlist mode.
        using (var unlistedPrivateReq = CreateProxiedRequest("192.168.1.50", "198.51.100.13", "https"))
        using (var unlistedPrivateRes = await client.SendAsync(unlistedPrivateReq))
        {
            Assert.Equal(HttpStatusCode.OK, unlistedPrivateRes.StatusCode);
            var payload = await unlistedPrivateRes.Content.ReadFromJsonAsync<ProbeResponse>();
            Assert.Equal("192.168.1.50", payload?.RemoteIp);
            Assert.False(payload?.IsHttps);
        }

        // Default loopback proxy remains trusted even when TrustPrivateNetworks is false.
        using (var loopbackReq = CreateProxiedRequest("127.0.0.1", "198.51.100.14", "https"))
        using (var loopbackRes = await client.SendAsync(loopbackReq))
        {
            Assert.Equal(HttpStatusCode.OK, loopbackRes.StatusCode);
            var payload = await loopbackRes.Content.ReadFromJsonAsync<ProbeResponse>();
            Assert.Equal("198.51.100.14", payload?.RemoteIp);
            Assert.True(payload?.IsHttps);
        }
    }

    [Fact]
    public async Task ForwardLimit_EnforcesSingleHopDefaultVersusMultiHopConfiguration()
    {
        // Default ForwardLimit = 1 stops after 1 rightmost hop (10.0.0.5).
        var (singleHopApp, singleHopClient) = await CreatePipelineHostAsync(configValues: null);
        await using (singleHopApp)
        using (singleHopClient)
        {
            using var req = CreateProxiedRequest("172.18.0.2", "198.51.100.10, 10.0.0.5", "https");
            using var res = await singleHopClient.SendAsync(req);

            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            var payload = await res.Content.ReadFromJsonAsync<ProbeResponse>();
            Assert.Equal("10.0.0.5", payload?.RemoteIp);
            Assert.True(payload?.IsHttps);
        }

        // ForwardLimit = 2 processes both trusted hops to resolve the original client IP (198.51.100.10).
        var (multiHopApp, multiHopClient) = await CreatePipelineHostAsync(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:ForwardLimit"] = "2"
        });
        await using (multiHopApp)
        using (multiHopClient)
        {
            using var req = CreateProxiedRequest("172.18.0.2", "198.51.100.10, 10.0.0.5", "https");
            using var res = await multiHopClient.SendAsync(req);

            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            var payload = await res.Content.ReadFromJsonAsync<ProbeResponse>();
            Assert.Equal("198.51.100.10", payload?.RemoteIp);
            Assert.True(payload?.IsHttps);
        }
    }
}
