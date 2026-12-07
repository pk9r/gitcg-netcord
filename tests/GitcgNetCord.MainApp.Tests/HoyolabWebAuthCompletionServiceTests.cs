using System.Net;
using System.Text;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Responses.GameRecordCard;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetCord;
using NetCord.Rest;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class HoyolabWebAuthCompletionServiceTests
{
    private sealed class FakeNotifier(bool result = true) : IHoyolabLinkNotifier
    {
        public int Calls { get; private set; }
        public GameRecord? LastRecord { get; private set; }

        public Task<bool> NotifyAccountLinkedAsync(
            HoyolabWebAuthSession session,
            GameRecord gameRecord,
            Guid addedAccountId,
            CancellationToken cancellationToken = default
        )
        {
            Calls++;
            LastRecord = gameRecord;
            return Task.FromResult(result);
        }
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }

    private sealed class SingleHandlerFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class StubRestRequestHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : IRestRequestHandler
    {
        public List<(HttpMethod Method, string Path)> Requests { get; } = [];
        public void AddDefaultHeader(string name, IEnumerable<string> values) { }
        public void Dispose() { }

        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.Method, request.RequestUri?.AbsolutePath ?? string.Empty));
            return Task.FromResult(handler(request));
        }
    }

    private static string CreateDummyBotToken(ulong botId = 123456789012345678UL)
    {
        var idB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(botId.ToString())).TrimEnd('=');
        return $"{idB64}.aaaaaa.bbbbbb";
    }

    private static AppDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"WebAuthCompletion_{Guid.NewGuid()}")
            .Options);

    private static HoyolabHttpClientService CreateHoyolabService(string gameRecordJson)
    {
        var handler = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(gameRecordJson, Encoding.UTF8, "application/json")
        });
        return new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler, disposeHandler: false),
            new SingleHandlerFactory(handler)
        );
    }

    private static HoyolabWebAuthSessionStore CreateStore()
    {
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        return new HoyolabWebAuthSessionStore(cache, Options.Create(new HoyolabWebAuthOptions()));
    }

    [Fact]
    public async Task CompleteAfterLoginAsync_SingleGenshinCharacter_PersistsConsumesSessionAndNotifies()
    {
        using var db = CreateDb();
        var accountService = new HoyolabAccountService(db, new DiscordUserService(db));
        var store = CreateStore();
        var notifier = new FakeNotifier(true);
        var hoyolab = CreateHoyolabService(
            """{"retcode":0,"message":"OK","data":{"list":[{"game_id":6,"game_role_id":"100","nickname":"Trailblazer","level":70,"region":"prod_official_usa","region_name":"America"},{"game_id":2,"game_role_id":"800123456","nickname":"Traveler","level":60,"region":"os_asia","region_name":"Asia Server"}]}}"""
        );

        var service = new HoyolabWebAuthCompletionService(
            hoyolab,
            accountService,
            store,
            notifier,
            NullLogger<HoyolabWebAuthCompletionService>.Instance
        );

        var session = await store.CreateSessionAsync(42UL, 99UL, "tok");
        var result = await service.CompleteAfterLoginAsync(session, new HoyolabAuthorize("hoyo1", "v2_tok"));

        Assert.Equal(WebAuthCompletionOutcome.Linked, result.Outcome);
        Assert.True(result.DiscordNotified);
        Assert.Equal("800123456", result.LinkedCharacter?.GameRoleId);
        Assert.Equal(1, notifier.Calls);

        // Session must be consumed
        Assert.Null(await store.GetSessionAsync(session.SessionId));

        var saved = (await accountService.GetHoyolabAccountsAsync(42UL)).ToList();
        var single = Assert.Single(saved);
        Assert.Equal("800123456", single.GameRoleId);
        Assert.Equal("v2_tok", single.Token);
    }

    [Fact]
    public async Task CompleteAfterLoginAsync_MultipleCharacters_MarksLinkedAndCompletesSelection()
    {
        using var db = CreateDb();
        var accountService = new HoyolabAccountService(db, new DiscordUserService(db));
        await accountService.AddHoyolabAccountAsync(42UL, "old", "old_tok", "800111222", "os_asia");

        var store = CreateStore();
        var notifier = new FakeNotifier(false); // Simulate closed DMs / expired interaction
        var hoyolab = CreateHoyolabService(
            """{"retcode":0,"message":"OK","data":{"list":[{"game_id":2,"game_role_id":"800111222","nickname":"Aether","level":60,"region":"os_asia","region_name":"Asia Server"},{"game_id":2,"game_role_id":"600333444","nickname":"Lumine","level":55,"region":"os_usa","region_name":"America Server"}]}}"""
        );

        var service = new HoyolabWebAuthCompletionService(
            hoyolab,
            accountService,
            store,
            notifier,
            NullLogger<HoyolabWebAuthCompletionService>.Instance
        );

        var session = await store.CreateSessionAsync(42UL, 99UL, "tok");
        var pending = await service.CompleteAfterLoginAsync(session, new HoyolabAuthorize("hoyo2", "v2_new"));

        Assert.Equal(WebAuthCompletionOutcome.CharacterSelectionRequired, pending.Outcome);
        Assert.NotNull(pending.SelectableCharacters);
        Assert.Equal(2, pending.SelectableCharacters.Count);
        Assert.True(pending.SelectableCharacters.Single(x => x.GameRoleId == "800111222").IsAlreadyLinked);
        Assert.False(pending.SelectableCharacters.Single(x => x.GameRoleId == "600333444").IsAlreadyLinked);

        var selected = await service.CompleteCharacterSelectionAsync(session.SessionId, "600333444");
        Assert.Equal(WebAuthCompletionOutcome.Linked, selected.Outcome);
        Assert.False(selected.DiscordNotified);
        Assert.Null(await store.GetSessionAsync(session.SessionId));

        var saved = (await accountService.GetHoyolabAccountsAsync(42UL)).ToList();
        Assert.Equal(2, saved.Count);
        Assert.Contains(saved, x => x.GameRoleId == "600333444" && x.Token == "v2_new");
    }

    [Fact]
    public async Task CompleteAfterLoginAsync_ZeroGenshinCharacters_ReturnsNoGenshinCharacters()
    {
        using var db = CreateDb();
        var accountService = new HoyolabAccountService(db, new DiscordUserService(db));
        var store = CreateStore();
        var notifier = new FakeNotifier();
        var hoyolab = CreateHoyolabService(
            """{"retcode":0,"message":"OK","data":{"list":[{"game_id":6,"game_role_id":"100","nickname":"Trailblazer","level":70,"region":"prod_official_usa","region_name":"America"}]}}"""
        );

        var service = new HoyolabWebAuthCompletionService(
            hoyolab,
            accountService,
            store,
            notifier,
            NullLogger<HoyolabWebAuthCompletionService>.Instance
        );

        var session = await store.CreateSessionAsync(42UL, 99UL, "tok");
        var result = await service.CompleteAfterLoginAsync(session, new HoyolabAuthorize("hoyo1", "v2_tok"));

        Assert.Equal(WebAuthCompletionOutcome.NoGenshinCharacters, result.Outcome);
        Assert.Equal(0, notifier.Calls);
        Assert.Empty(await accountService.GetHoyolabAccountsAsync(42UL));
    }

    [Fact]
    public async Task DiscordHoyolabLinkNotifier_FallsBackToDmWhenInteractionExpired()
    {
        var handler = new StubRestRequestHandler(req =>
        {
            var path = req.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Contains("/webhooks/", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.Unauthorized)
                {
                    Content = new StringContent("""{"message":"Invalid Webhook Token"}""", Encoding.UTF8, "application/json")
                };
            }

            if (path.EndsWith("/users/@me/channels", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"id":"88888","type":1}""", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"id":"1","type":0,"channel_id":"88888","author":{"id":"123456789012345678","username":"Bot","discriminator":"0","bot":true},"content":"","attachments":[],"embeds":[],"mentions":[],"mention_roles":[],"pinned":false,"mention_everyone":false,"tts":false,"timestamp":"2026-12-08T00:00:00+00:00","flags":0,"components":[]}""",
                    Encoding.UTF8,
                    "application/json"
                )
            };
        });

        using var restClient = new RestClient(
            new BotToken(CreateDummyBotToken()),
            new RestClientConfiguration { RequestHandler = handler }
        );

        var notifier = new DiscordHoyolabLinkNotifier(restClient, NullLogger<DiscordHoyolabLinkNotifier>.Instance);
        var session = new HoyolabWebAuthSession(
            "sess",
            42UL,
            123456789012345678UL,
            "expired-tok",
            DateTimeOffset.UtcNow.AddMinutes(-20),
            "dev",
            DateTimeOffset.UtcNow.AddMinutes(5),
            HoyolabWebAuthSessionState.PendingLogin,
            0
        );
        var record = new GameRecord
        {
            GameId = 2,
            GameRoleId = "800123456",
            Nickname = "Traveler",
            Level = 60,
            Region = "os_asia",
            RegionName = "Asia Server"
        };

        var delivered = await notifier.NotifyAccountLinkedAsync(session, record, Guid.NewGuid());

        Assert.True(delivered);
        Assert.Contains(handler.Requests, r => r.Path.Contains("/webhooks/", StringComparison.Ordinal));
        Assert.Contains(handler.Requests, r => r.Path.EndsWith("/users/@me/channels", StringComparison.Ordinal));
        Assert.Contains(handler.Requests, r => r.Path.EndsWith("/channels/88888/messages", StringComparison.Ordinal));
    }
}
