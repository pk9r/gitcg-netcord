using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.Core.Models;
using GitcgNetCord.InternalApi;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient.Models;
using HoyolabHttpClient.Responses.GcgCardList;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NetCord;
using NetCord.Gateway;
using NetCord.Hosting.Rest;
using NetCord.Rest;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class InternalApiServiceTests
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

    private sealed class StubHoyolabMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(handler(request));
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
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

    private static HttpResponseMessage CreateCardListHttpResponse(int totalGames, int totalWins)
    {
        var response = new Response
        {
            Retcode = 0,
            Message = "OK",
            Data = new Data
            {
                IsLast = true,
                NextOffset = 0,
                Stats = new Stats { Nickname = "Traveler", Level = 10 },
                CardList =
                [
                    new Card { Id = 1101, Name = "Ganyu", CardType = "CardTypeCharacter", UseCount = totalGames, Proficiency = totalWins },
                    new Card { Id = 1201, Name = "Barbara", CardType = "CardTypeCharacter", UseCount = totalGames, Proficiency = totalWins },
                    new Card { Id = 1301, Name = "Diluc", CardType = "CardTypeCharacter", UseCount = totalGames, Proficiency = totalWins }
                ]
            }
        };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(response), Encoding.UTF8, "application/json")
        };
    }

    [Fact]
    public void InternalApiHost_WhenDiscordTokenMissing_FailsFast()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            InternalApiHost.Build(
                [],
                builder =>
                {
                    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Discord:Token"] = "",
                        ["Token"] = ""
                    });
                },
                useExternalBackingServices: false
            )
        );

        Assert.Contains("Discord bot token is missing", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InternalApiHost_WhenOpenBaoAppRoleIncomplete_FailsFast()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            InternalApiHost.Build(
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
    public void InternalApiHost_RegistersRestClientAndDailyReportServicesWithoutGatewayOrWorkers()
    {
        var token = CreateDummyBotToken();
        using var app = InternalApiHost.Build(
            ["--environment", Environments.Production],
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Discord:Token"] = token
                });
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"InternalApiDi_{Guid.NewGuid()}"));
            },
            useExternalBackingServices: false
        );

        Assert.NotNull(app.Services.GetService<RestClient>());
        Assert.Null(app.Services.GetService<GatewayClient>());

        using (var scope = app.Services.CreateScope())
        {
            Assert.NotNull(scope.ServiceProvider.GetService<DailySnapshotProcessor>());
            Assert.NotNull(scope.ServiceProvider.GetService<DailyReportDeliveryService>());
            Assert.NotNull(scope.ServiceProvider.GetService<CardSnapshotService>());
        }

        var hostedServices = app.Services.GetServices<IHostedService>().ToList();
        Assert.DoesNotContain(hostedServices, s => s is DailySnapshotWorker or VersionSnapshotWorker);
    }

    [Fact]
    public async Task InternalApiHost_InProduction_ExposesDailyTriggerAndHealthWithoutScalarOrAuthPages()
    {
        var token = CreateDummyBotToken();
        var isReady = true;

        var app = InternalApiHost.Build(
            ["--environment", Environments.Production],
            builder =>
            {
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Discord:Token"] = token
                });
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"InternalApiProd_{Guid.NewGuid()}"));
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

            var scalarResponse = await client.GetAsync("/scalar/v1");
            Assert.Equal(HttpStatusCode.NotFound, scalarResponse.StatusCode);

            var authPageResponse = await client.GetAsync("/auth/hoyolab");
            Assert.Equal(HttpStatusCode.NotFound, authPageResponse.StatusCode);

            var triggerMissingResponse = await client.PostAsync("/api/reports/daily/trigger?uid=999999999", null);
            Assert.Equal(HttpStatusCode.NotFound, triggerMissingResponse.StatusCode);
            var payload = await triggerMissingResponse.Content.ReadFromJsonAsync<DailyReportTriggerResponse>();
            Assert.NotNull(payload);
            Assert.False(payload.Success);
            Assert.Contains("999999999", payload.Message);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public async Task InternalApiHost_InDevelopment_ExposesOpenApiAndScalar()
    {
        var token = CreateDummyBotToken();
        var app = InternalApiHost.Build(
            ["--environment", Environments.Development],
            builder =>
            {
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Discord:Token"] = token
                });
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"InternalApiDev_{Guid.NewGuid()}"));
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

            var openApiResponse = await client.GetAsync("/openapi/v1.json");
            Assert.Equal(HttpStatusCode.OK, openApiResponse.StatusCode);
            var openApiJson = await openApiResponse.Content.ReadAsStringAsync();
            Assert.Contains("/api/reports/daily/trigger", openApiJson);

            var scalarResponse = await client.GetAsync("/scalar/v1");
            Assert.Equal(HttpStatusCode.OK, scalarResponse.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public async Task InternalApiHost_TriggerEndpoint_ProcessesAccountAndDeliversReportViaRestClient()
    {
        var botId = 123456789012345678UL;
        var token = CreateDummyBotToken(botId);
        var dbName = $"InternalApiTrigger_{Guid.NewGuid()}";

        var restHandler = new StubRestRequestHandler(req =>
        {
            var path = req.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Contains("/emojis", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("""{"message":"emoji lookup unavailable"}""", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"id":"101","type":0,"channel_id":"555","author":{"id":"123456789012345678","username":"Bot","discriminator":"0","bot":true},"content":"","attachments":[],"embeds":[],"mentions":[],"mention_roles":[],"pinned":false,"mention_everyone":false,"tts":false,"timestamp":"2026-12-12T00:00:00+00:00","flags":0,"components":[]}""",
                    Encoding.UTF8,
                    "application/json"
                )
            };
        });

        var hoyolabHandler = new StubHoyolabMessageHandler(_ => CreateCardListHttpResponse(totalGames: 12, totalWins: 8));
        using var hoyolabHttp = new HttpClient(hoyolabHandler, disposeHandler: false);

        var app = InternalApiHost.Build(
            ["--environment", Environments.Production],
            builder =>
            {
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Discord:Token"] = token
                });
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
                builder.Services.Configure<RestClientOptions>(o => o.RequestHandler = restHandler);
                builder.Services.Replace(ServiceDescriptor.Singleton<IHttpClientFactory>(new StubHttpClientFactory(hoyolabHandler)));
                builder.Services.Replace(ServiceDescriptor.Singleton(hoyolabHttp));
            },
            useExternalBackingServices: false
        );

        using (var seedScope = app.Services.CreateScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var accountId = Guid.NewGuid();
            db.HoyolabAccounts.Add(new HoyolabAccount
            {
                Id = accountId,
                DiscordUserId = 1001UL,
                HoyolabUserId = "42",
                Token = "tok",
                GameRoleId = "800123456",
                Region = "os_asia",
                IsDailySnapshotEnabled = true
            });
            db.DiscordDailyReportThreads.Add(new DiscordDailyReportThread
            {
                ThreadId = 555UL,
                GuildId = 0UL,
                DiscordUserId = 1001UL,
                HoyolabAccountId = accountId,
                IsEnabled = true
            });
            await db.SaveChangesAsync();
        }

        await using var _ = app;
        await app.StartAsync();

        try
        {
            var baseAddress = new Uri(
                app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()
            );
            using var client = new HttpClient { BaseAddress = baseAddress };

            var response = await client.PostAsJsonAsync(
                "/api/reports/daily/trigger",
                new DailyReportTriggerRequest(Uid: "800123456", ForceUpdate: true)
            );

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<DailyReportTriggerResponse>();
            Assert.NotNull(body);
            Assert.True(body.Success);
            Assert.Equal(1, body.ProcessedCount);
            var accountResult = Assert.Single(body.Accounts);
            Assert.Equal("800123456", accountResult.GameRoleId);
            Assert.Equal(12, accountResult.TotalGames);
            Assert.Equal(8, accountResult.TotalWins);
            Assert.Equal(1, accountResult.DeliveredThreadsCount);

            Assert.Contains(restHandler.Requests, r => r.Method == HttpMethod.Get && r.Uri.Contains($"/applications/{botId}/emojis"));
            Assert.Contains(restHandler.Requests, r => r.Method == HttpMethod.Post && r.Uri.Contains("/channels/555/messages"));
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task DailyReportDeliveryService_RestClient403Or404_DisablesSubscription(HttpStatusCode statusCode)
    {
        var handler = new StubRestRequestHandler(req =>
        {
            var path = req.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Contains("/emojis", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"items":[]}""", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent("""{"message":"Missing Access","code":50001}""", Encoding.UTF8, "application/json")
            };
        });

        using var restClient = new RestClient(
            new BotToken(CreateDummyBotToken()),
            new RestClientConfiguration { RequestHandler = handler }
        );

        using var dbContext = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"DailyDelivery403404_{Guid.NewGuid()}")
                .Options
        );

        var account = new HoyolabAccount
        {
            Id = Guid.NewGuid(),
            DiscordUserId = 1001UL,
            HoyolabUserId = "1",
            Token = "tok",
            GameRoleId = "800000001",
            Region = "os_asia",
            IsDailySnapshotEnabled = true
        };
        var sub = new DiscordDailyReportThread
        {
            ThreadId = 888UL,
            GuildId = 0UL,
            DiscordUserId = 1001UL,
            HoyolabAccountId = account.Id,
            IsEnabled = true
        };
        var currentSnapshot = new CardSnapshot
        {
            Id = Guid.NewGuid(),
            GameUid = account.GameRoleId,
            Region = account.Region,
            Name = "daily-20261212",
            SnapshotType = SnapshotType.Daily,
            CreatedAt = DateTimeOffset.UtcNow,
            TotalGames = 10,
            TotalWins = 6,
            CardData = []
        };

        dbContext.HoyolabAccounts.Add(account);
        dbContext.DiscordDailyReportThreads.Add(sub);
        dbContext.CardSnapshots.Add(currentSnapshot);
        await dbContext.SaveChangesAsync();

        var cache = CreateMemoryHybridCache();
        var emojiService = new ApplicationEmojiCacheService(
            restClient,
            cache,
            NullLogger<ApplicationEmojiCacheService>.Instance
        );
        var deliveryService = new DailyReportDeliveryService(
            dbContext,
            new DiscordDailyReportService(dbContext),
            new CardStatsCalculator(),
            restClient,
            NullLogger<DailyReportDeliveryService>.Instance,
            cache,
            emojiService
        );

        var delivered = await deliveryService.DeliverReportsAsync(
            account,
            [],
            currentSnapshot,
            new DateTime(2026, 12, 12)
        );

        Assert.Equal(0, delivered);
        var storedSub = await dbContext.DiscordDailyReportThreads.SingleAsync(x => x.Id == sub.Id);
        Assert.False(storedSub.IsEnabled);
    }

    [Fact]
    public void MainApp_AddAppServices_RegistersSharedDailySnapshotWorkersAndProcessor()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddDistributedMemoryCache();
        services.AddHybridCache();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"MainAppDailyDi_{Guid.NewGuid()}"));
        services.AddSingleton(new RestClient(new BotToken(CreateDummyBotToken())));
        services.AddHoyolabServices();
        services.AddAppServices();

        var hostedServiceTypes = services
            .Where(d => d.ServiceType == typeof(IHostedService))
            .Select(d => d.ImplementationType)
            .ToList();

        Assert.Contains(typeof(DailySnapshotWorker), hostedServiceTypes);
        Assert.Contains(typeof(VersionSnapshotWorker), hostedServiceTypes);
        Assert.Contains(services, d => d.ServiceType == typeof(DailySnapshotProcessor));
        Assert.Contains(services, d => d.ServiceType == typeof(DailyReportDeliveryService));
    }

    [Fact]
    public async Task InternalApiHost_HeadlessDevelopment_StartsAndServesHealthAndDailyTriggerWithoutDiscordToken()
    {
        var app = InternalApiHost.Build(
            [
                "--environment", Environments.Development,
                "--Discord:AllowHeadlessInDevelopment=true"
            ],
            builder =>
            {
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase($"InternalApiHeadless_{Guid.NewGuid()}"));
            },
            useExternalBackingServices: false
        );

        await using var _ = app;
        await app.StartAsync();

        try
        {
            Assert.Null(app.Services.GetService<RestClient>());

            var baseAddress = new Uri(
                app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()
            );
            using var client = new HttpClient { BaseAddress = baseAddress };

            var healthResponse = await client.GetAsync("/health");
            var aliveResponse = await client.GetAsync("/alive");
            var triggerResponse = await client.PostAsync("/api/reports/daily/trigger?uid=999999999", null);

            Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);
            Assert.Equal(HttpStatusCode.OK, aliveResponse.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, triggerResponse.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }
}
