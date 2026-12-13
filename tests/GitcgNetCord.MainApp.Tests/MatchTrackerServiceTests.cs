using System.Net;
using System.Text;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.MatchTracker;
using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NetCord;
using NetCord.Gateway;
using NetCord.Rest;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class MatchTrackerServiceTests
{
    private sealed class StubRestRequestHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : IRestRequestHandler
    {
        public List<(HttpMethod Method, string Uri, string? Body)> Requests { get; } = [];

        public void AddDefaultHeader(string name, IEnumerable<string> values)
        {
        }

        public void Dispose()
        {
        }

        public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content != null
                ? await request.Content.ReadAsStringAsync(cancellationToken)
                : null;
            Requests.Add((request.Method, request.RequestUri?.ToString() ?? string.Empty, body));
            return handler(request);
        }
    }

    private static string CreateDummyBotToken(ulong botId = 123456789012345678UL)
    {
        var idB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(botId.ToString())).TrimEnd('=');
        return $"{idB64}.aaaaaa.bbbbbb";
    }

    private static HybridCache CreateMemoryHybridCache()
    {
        var services = new ServiceCollection();
        services.AddDistributedMemoryCache();
        services.AddHybridCache();
        return services.BuildServiceProvider().GetRequiredService<HybridCache>();
    }

    [Fact]
    public void MatchTrackerHost_BuildsSuccessfullyWithoutDiscordToken()
    {
        using var app = MatchTrackerHost.Build(
            ["--environment", Environments.Production],
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Discord:Token"] = "",
                    ["Token"] = ""
                });
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"TrackerNoToken_{Guid.NewGuid()}"));
            },
            useExternalBackingServices: false
        );

        Assert.NotNull(app);
        Assert.Null(app.Services.GetService<RestClient>());
        Assert.Null(app.Services.GetService<GatewayClient>());
        Assert.Null(app.Services.GetService<IMatchCardImageCreator>());
    }

    [Fact]
    public void MatchTrackerHost_WhenOpenBaoAppRoleIncomplete_FailsFast()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            MatchTrackerHost.Build(
                [
                    "--OPENBAO_ADDR=https://vault.example.invalid",
                    "--OPENBAO_ROLE_ID=only-role-id",
                    "--OPENBAO_SECRET_ID="
                ],
                useExternalBackingServices: false
            )
        );

        Assert.Contains("OpenBao AppRole configuration is incomplete", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MatchTrackerHost_RegistersPollingWorkerWithoutDiscordOrGitcgSkia()
    {
        using var app = MatchTrackerHost.Build(
            ["--environment", Environments.Production],
            builder =>
            {
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"TrackerDi_{Guid.NewGuid()}"));
            },
            useExternalBackingServices: false
        );

        Assert.Null(app.Services.GetService<RestClient>());
        Assert.Null(app.Services.GetService<IMatchNotificationSender>());
        Assert.Null(app.Services.GetService<IMatchCardImageCreator>());
        Assert.Null(app.Services.GetService<GatewayClient>());

        using (var scope = app.Services.CreateScope())
        {
            Assert.NotNull(scope.ServiceProvider.GetService<IMatchNotificationDispatcher>());
            Assert.NotNull(scope.ServiceProvider.GetService<MatchTrackingProcessor>());
        }

        var hostedServices = app.Services.GetServices<IHostedService>().ToList();
        Assert.Contains(hostedServices, s => s is MatchTrackingWorker);
    }

    [Fact]
    public async Task MatchTrackerHost_ExposesHealthAndAliveWithoutBotTriggerRoutes()
    {
        var isReady = true;

        var app = MatchTrackerHost.Build(
            ["--environment", Environments.Production],
            builder =>
            {
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"TrackerHttp_{Guid.NewGuid()}"));
                builder.Services.AddHealthChecks()
                    .AddCheck("backing_store", () => isReady ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("db down"), ["ready"]);
            },
            useExternalBackingServices: false
        );

        await using var _ = app;
        await app.StartAsync();

        try
        {
            var baseAddress = new Uri(
                app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()
            );
            using var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false })
            {
                BaseAddress = baseAddress
            };

            var healthyResponse = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.OK, healthyResponse.StatusCode);
            Assert.False(healthyResponse.Headers.Contains("Strict-Transport-Security"));

            isReady = false;
            var unhealthyResponse = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, unhealthyResponse.StatusCode);

            var aliveResponse = await client.GetAsync("/alive");
            Assert.Equal(HttpStatusCode.OK, aliveResponse.StatusCode);

            var botRouteResponse = await client.PostAsync("/api/reports/daily/trigger", null);
            Assert.Equal(HttpStatusCode.NotFound, botRouteResponse.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public void MainApp_AddAppServices_DoesNotRegisterMatchTrackingWorker()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddDistributedMemoryCache();
        services.AddHybridCache();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"MainAppDi_{Guid.NewGuid()}"));
        services.AddSingleton(new RestClient(new BotToken(CreateDummyBotToken())));
        services.AddHoyolabServices();
        services.AddAppServices();

        var hostedServiceTypes = services
            .Where(d => d.ServiceType == typeof(IHostedService))
            .Select(d => d.ImplementationType)
            .ToList();

        Assert.DoesNotContain(typeof(MatchTrackingWorker), hostedServiceTypes);
        Assert.Contains(typeof(DailySnapshotWorker), hostedServiceTypes);
        Assert.Contains(typeof(VersionSnapshotWorker), hostedServiceTypes);
        Assert.Contains(typeof(MatchNotificationConsumerWorker), hostedServiceTypes);
    }

    [Fact]
    public async Task DiscordMatchNotificationSender_DeliversViaRestClient_AndFallsBackWhenEmojiFetchFails()
    {
        var botId = 123456789012345678UL;
        var handler = new StubRestRequestHandler(req =>
        {
            var path = req.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Contains("/emojis", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("{\"message\":\"discord error\"}", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"id":"1","type":0,"channel_id":"777","author":{"id":"123456789012345678","username":"Bot","discriminator":"0","bot":true},"content":"","attachments":[],"embeds":[],"mentions":[],"mention_roles":[],"pinned":false,"mention_everyone":false,"tts":false,"timestamp":"2026-12-07T00:00:00+00:00","flags":0,"components":[]}""",
                    Encoding.UTF8,
                    "application/json"
                )
            };
        });

        using var restClient = new RestClient(
            new BotToken(CreateDummyBotToken(botId)),
            new RestClientConfiguration { RequestHandler = handler }
        );
        var sender = new DiscordMatchNotificationSender(
            restClient,
            NullLogger<DiscordMatchNotificationSender>.Instance,
            CreateMemoryHybridCache()
        );

        var emojis = await sender.GetApplicationEmojisMapAsync();
        Assert.Empty(emojis);

        using var dbContext = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"RestDelivery_{Guid.NewGuid()}")
                .Options
        );
        var account = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001,
            HoyolabUserId = "1",
            Token = "tok",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsMatchTrackingEnabled = true
        };
        dbContext.DiscordUsers.Add(new DiscordUser { Id = 1001 });
        dbContext.HoyolabAccounts.Add(account);
        dbContext.MatchTrackingDestinations.Add(new MatchTrackingDestination
        {
            DestinationId = 777,
            GuildId = 0,
            DiscordUserId = 1001,
            HoyolabAccountId = account.Id,
            IsEnabled = true
        });
        await dbContext.SaveChangesAsync();

        var match = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            GameUid = account.GameRoleId,
            Region = account.Region,
            GameId = "10",
            MatchType = "Matching Mode",
            MatchTimeUtc = DateTimeOffset.UtcNow,
            IsWin = true,
            SelfName = "Player",
            OppositeName = "Opponent",
            SelfLineupCardIds = [1101, 1201, 1301],
            OppositeLineupCardIds = [1102, 1202, 1302],
            IsWhitelistedMode = true,
            IsStatsIncluded = true
        };

        var delivery = new MatchNotificationDeliveryService(
            new MatchTrackingDestinationService(dbContext),
            sender,
            NullLogger<MatchNotificationDeliveryService>.Instance
        );

        var delivered = await delivery.DeliverMatchNotificationAsync(account, match, emojis);

        Assert.Equal(1, delivered);
        Assert.Contains(handler.Requests, r => r.Method == HttpMethod.Get && r.Uri.Contains($"/applications/{botId}/emojis"));
        Assert.Contains(handler.Requests, r => r.Method == HttpMethod.Post && r.Uri.Contains("/channels/777/messages") && r.Body != null && r.Body.Contains(":question:"));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task DiscordMatchNotificationSender_RestClient403Or404_DisablesDestination(HttpStatusCode statusCode)
    {
        var handler = new StubRestRequestHandler(_ => new HttpResponseMessage(statusCode)
        {
            Content = new StringContent("""{"message":"Missing Access","code":50001}""", Encoding.UTF8, "application/json")
        });

        using var restClient = new RestClient(
            new BotToken(CreateDummyBotToken()),
            new RestClientConfiguration { RequestHandler = handler }
        );
        var sender = new DiscordMatchNotificationSender(
            restClient,
            NullLogger<DiscordMatchNotificationSender>.Instance
        );

        using var dbContext = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"Rest403404_{Guid.NewGuid()}")
                .Options
        );
        var account = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001,
            HoyolabUserId = "1",
            Token = "tok",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsMatchTrackingEnabled = true
        };
        var dest = new MatchTrackingDestination
        {
            DestinationId = 888,
            GuildId = 0,
            DiscordUserId = 1001,
            HoyolabAccountId = account.Id,
            IsEnabled = true
        };
        var match = new TrackedMatch
        {
            Id = Guid.NewGuid(),
            GameUid = account.GameRoleId,
            Region = account.Region,
            GameId = "10",
            MatchType = "Matching Mode",
            MatchTimeUtc = DateTimeOffset.UtcNow,
            IsWin = true,
            SelfName = "Player",
            OppositeName = "Opponent",
            SelfLineupCardIds = [1101, 1201, 1301],
            OppositeLineupCardIds = [1102, 1202, 1302],
            IsWhitelistedMode = true,
            IsStatsIncluded = true
        };
        dbContext.DiscordUsers.Add(new DiscordUser { Id = 1001 });
        dbContext.HoyolabAccounts.Add(account);
        dbContext.MatchTrackingDestinations.Add(dest);
        dbContext.TrackedMatches.Add(match);
        await dbContext.SaveChangesAsync();

        var delivery = new MatchNotificationDeliveryService(
            new MatchTrackingDestinationService(dbContext),
            sender,
            NullLogger<MatchNotificationDeliveryService>.Instance
        );

        var delivered = await delivery.DeliverMatchNotificationAsync(account, match);

        Assert.Equal(0, delivered);
        var storedDest = await dbContext.MatchTrackingDestinations.SingleAsync(x => x.Id == dest.Id);
        Assert.False(storedDest.IsEnabled);
    }

    [Fact]
    public void CacheEntryOptions_ConfigureBoundedLocalCacheExpiration()
    {
        Assert.Equal(TimeSpan.FromHours(1), ApplicationEmojiCacheService.CacheEntryOptions.Expiration);
        Assert.Equal(TimeSpan.FromMinutes(5), ApplicationEmojiCacheService.CacheEntryOptions.LocalCacheExpiration);

        Assert.Equal(TimeSpan.FromHours(1), HoyolabCardRoleService.CacheEntryOptions.Expiration);
        Assert.Equal(TimeSpan.FromMinutes(5), HoyolabCardRoleService.CacheEntryOptions.LocalCacheExpiration);
    }

    [Fact]
    public void MatchTrackingStreamSerializer_RoundTripsAndRejectsMalformedEntries()
    {
        var evt = new MatchDetectedEvent(
            AccountId: Guid.NewGuid(),
            TrackedMatchId: Guid.NewGuid(),
            GameUid: "800000001",
            Region: "os_asia",
            DetectedAtUtc: new DateTimeOffset(2026, 12, 13, 2, 0, 0, TimeSpan.Zero)
        );

        var entries = MatchTrackingStreamSerializer.ToNameValueEntries(evt);
        Assert.True(MatchTrackingStreamSerializer.TryParse(entries, out var parsed));
        Assert.Equal(evt, parsed);

        Assert.False(MatchTrackingStreamSerializer.TryParse([], out _));
        Assert.False(MatchTrackingStreamSerializer.TryParse(
            [
                new StackExchange.Redis.NameValueEntry(MatchTrackingStreamSerializer.AccountIdField, "not-a-guid"),
                new StackExchange.Redis.NameValueEntry(MatchTrackingStreamSerializer.MatchIdField, Guid.NewGuid().ToString())
            ],
            out _
        ));
    }

    [Fact]
    public async Task MatchNotificationConsumerWorker_ProcessesValidAndMissingRecordsSafely()
    {
        var dbName = $"ConsumerWorkerDb_{Guid.NewGuid()}";
        var handler = new StubRestRequestHandler(req =>
        {
            var path = req.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Contains("/emojis", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("[]", Encoding.UTF8, "application/json")
                };
            }

            if (req.RequestUri?.ToString().Contains("roles", StringComparison.OrdinalIgnoreCase) == true)
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"retcode":0,"message":"OK","data":{"roles":[]}}""", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"id":"1","type":0,"channel_id":"777","author":{"id":"123456789012345678","username":"Bot","discriminator":"0","bot":true},"content":"","attachments":[],"embeds":[],"mentions":[],"mention_roles":[],"pinned":false,"mention_everyone":false,"tts":false,"timestamp":"2026-12-13T00:00:00+00:00","flags":0,"components":[]}""",
                    Encoding.UTF8,
                    "application/json"
                )
            };
        });

        using var restClient = new RestClient(
            new BotToken(CreateDummyBotToken()),
            new RestClientConfiguration { RequestHandler = handler }
        );

        var httpHandler = new SimpleStubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"retcode":0,"message":"OK","data":{"roles":[]}}""", Encoding.UTF8, "application/json")
        });

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddDistributedMemoryCache();
        services.AddHybridCache();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddSingleton(restClient);
        services.AddSingleton<IHttpClientFactory>(new SimpleStubHttpClientFactory(httpHandler));
        services.AddHttpClient();
        services.AddHoyolabCoreServices();
        services.AddMatchTrackingCoreServices();

        await using var provider = services.BuildServiceProvider();

        var accountId = Guid.NewGuid();
        var matchId = Guid.NewGuid();
        using (var seedScope = provider.CreateScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.DiscordUsers.Add(new DiscordUser { Id = 1001 });
            db.HoyolabAccounts.Add(new HoyolabAccount
            {
                Id = accountId,
                DiscordUserId = 1001,
                HoyolabUserId = "1",
                Token = "tok",
                GameRoleId = "800000001",
                Region = "os_asia",
                IsMatchTrackingEnabled = true
            });
            db.MatchTrackingDestinations.Add(new MatchTrackingDestination
            {
                DestinationId = 777,
                GuildId = 0,
                DiscordUserId = 1001,
                HoyolabAccountId = accountId,
                IsEnabled = true
            });
            db.TrackedMatches.Add(new TrackedMatch
            {
                Id = matchId,
                GameUid = "800000001",
                Region = "os_asia",
                GameId = "10",
                MatchType = "Matching Mode",
                MatchTimeUtc = DateTimeOffset.UtcNow,
                IsWin = true,
                SelfName = "Player",
                OppositeName = "Opponent",
                IsWhitelistedMode = true,
                IsStatsIncluded = true
            });
            await db.SaveChangesAsync();
        }

        var worker = new MatchNotificationConsumerWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Options.Options.Create(new Core.Configuration.MatchTrackingOptions()),
            NullLogger<MatchNotificationConsumerWorker>.Instance
        );

        var deliveredHandled = await worker.ProcessEventAsync(
            new MatchDetectedEvent(accountId, matchId, "800000001", "os_asia", DateTimeOffset.UtcNow),
            CancellationToken.None
        );
        Assert.True(deliveredHandled);
        Assert.Contains(handler.Requests, r => r.Method == HttpMethod.Post && r.Uri.Contains("/channels/777/messages"));

        // Missing account / missing match should ACK (return true) rather than poison-looping.
        Assert.True(await worker.ProcessEventAsync(
            new MatchDetectedEvent(Guid.NewGuid(), matchId, "800000001", "os_asia", DateTimeOffset.UtcNow),
            CancellationToken.None
        ));
        Assert.True(await worker.ProcessEventAsync(
            new MatchDetectedEvent(accountId, Guid.NewGuid(), "800000001", "os_asia", DateTimeOffset.UtcNow),
            CancellationToken.None
        ));
    }

    private sealed class SimpleStubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    private sealed class SimpleStubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
