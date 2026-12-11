using System.Net;
using System.Text;
using System.Text.Json;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Responses.GameRecordCard;
using HoyolabHttpClient.Responses.WebLoginByPassword;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class HoyolabWebAuthTests
{
    private sealed class FakeNotifier(bool result = true) : IHoyolabLinkNotifier
    {
        public int Calls { get; private set; }

        public Task<bool> NotifyAccountLinkedAsync(
            HoyolabWebAuthSession session,
            GameRecord gameRecord,
            Guid addedAccountId,
            CancellationToken cancellationToken = default
        )
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Messages.Add(formatter(state, exception));
    }

    private sealed class RecordingHttpMessageHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responder
    ) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Requests.Add(request);
            return Task.FromResult(responder(request));
        }
    }

    private sealed class SingleHandlerHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static HoyolabHttpClientService CreateHoyolabService(HttpMessageHandler handler) =>
        new(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler, disposeHandler: false),
            new SingleHandlerHttpClientFactory(handler)
        );

    private static AppDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"WebAuthWorkflow_{Guid.NewGuid()}")
            .Options);

    private static HoyolabWebAuthOptions CreateEnabledOptions(
        int maxLoginAttemptsPerSession = 5,
        int userRateLimitMaxAttempts = 10
    ) =>
        new()
        {
            PublicBaseUrl = "https://bot.example.com",
            SessionTtlMinutes = 5,
            MaxLoginAttemptsPerSession = maxLoginAttemptsPerSession,
            UserRateLimitMaxAttempts = userRateLimitMaxAttempts,
            UserRateLimitWindowMinutes = 10
        };

    private static HoyolabWebAuthSessionStore CreateStore(HoyolabWebAuthOptions? options = null)
    {
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        return new HoyolabWebAuthSessionStore(cache, Options.Create(options ?? CreateEnabledOptions()));
    }

    private static HoyolabWebAuthWorkflowService CreateWorkflow(
        HoyolabWebAuthSessionStore store,
        HoyolabHttpClientService hoyolab,
        HoyolabAccountService accountService,
        IHoyolabLinkNotifier notifier,
        HoyolabWebAuthOptions? options = null,
        ILogger<HoyolabWebAuthWorkflowService>? logger = null
    )
    {
        var completion = new HoyolabWebAuthCompletionService(
            hoyolab,
            accountService,
            store,
            notifier,
            NullLogger<HoyolabWebAuthCompletionService>.Instance
        );

        return new HoyolabWebAuthWorkflowService(
            store,
            hoyolab,
            completion,
            accountService,
            Options.Create(options ?? CreateEnabledOptions()),
            logger ?? NullLogger<HoyolabWebAuthWorkflowService>.Instance
        );
    }

    [Fact]
    public void AigisChallengeTryParse_AndSolutionHeader_WorkCorrectly()
    {
        const string header =
            """{"session_id":"abc_SG","mmt_type":1,"data":"{\"success\":1,\"gt\":\"gt123\",\"challenge\":\"ch456\",\"new_captcha\":1}"}""";

        var parsed = AigisChallengeResult.TryParse(header);
        Assert.NotNull(parsed);
        Assert.Equal("abc_SG", parsed.SessionId);
        Assert.Equal(1, parsed.MmtType);
        Assert.Equal("gt123", parsed.GeetestV3?.Gt);
        Assert.Equal("ch456", parsed.GeetestV3?.Challenge);

        var encodedHeader = new AigisSolution("sess_1", "c_1", "v_1", "s_1").ToHeaderValue();
        var parts = encodedHeader.Split(';', 2);
        Assert.Equal("sess_1", parts[0]);
        using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(parts[1])));
        Assert.Equal("c_1", doc.RootElement.GetProperty("geetest_challenge").GetString());
        Assert.Equal("v_1", doc.RootElement.GetProperty("geetest_validate").GetString());
        Assert.Equal("s_1", doc.RootElement.GetProperty("geetest_seccode").GetString());
    }

    [Fact]
    public void RiskVerifyChallengeTryParse_AndSolutionHeader_WorkCorrectly()
    {
        const string header =
            """{"risk_ticket":"risk_123_SG","verify_str":"{\"ticket\":\"act_456_SG\",\"verify_type\":\"2\"}"}""";

        var parsed = RiskVerifyChallenge.TryParse(header);
        Assert.NotNull(parsed);
        Assert.Equal("risk_123_SG", parsed.RiskTicket);
        Assert.Equal("act_456_SG", parsed.ActionTicket);
        Assert.Equal("2", parsed.VerifyType);

        var headerValue = new RiskVerifySolution("risk_123_SG").ToHeaderValue();
        using var doc = JsonDocument.Parse(headerValue);
        Assert.Equal("risk_123_SG", doc.RootElement.GetProperty("risk_ticket").GetString());
    }

    [Fact]
    public async Task WebLoginByPasswordAttemptAsync_TargetsSgPublicApiAndParsesCaptchaAndVerify()
    {
        var call = 0;
        var handler = new RecordingHttpMessageHandler(_ =>
        {
            call++;
            if (call == 1)
            {
                var resp = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"data":null,"message":"NA","retcode":-3101}""", Encoding.UTF8, "application/json")
                };
                resp.Headers.Add(
                    "X-Rpc-Aigis",
                    """{"session_id":"ee99_SG","mmt_type":1,"data":"{\"success\":1,\"gt\":\"9ce322\",\"challenge\":\"521840\",\"new_captcha\":1}"}"""
                );
                return resp;
            }

            var verifyResp = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"data":null,"message":"New device","retcode":-3239}""", Encoding.UTF8, "application/json")
            };
            verifyResp.Headers.Add(
                "X-Rpc-Verify",
                """{"risk_ticket":"risk_1_SG","verify_str":"{\"ticket\":\"act_1_SG\",\"verify_type\":\"2\"}"}"""
            );
            return verifyResp;
        });

        var service = CreateHoyolabService(handler);

        var first = await service.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest("user@example.com", "secret", DeviceId: "dev-1")
        );
        Assert.Equal(WebLoginAttemptStatus.CaptchaRequired, first.Status);
        Assert.Equal("https://sg-public-api.hoyolab.com/account/ma-passport/api/webLoginByPassword", handler.Requests[0].RequestUri?.ToString());

        var second = await service.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest("user@example.com", "secret", DeviceId: "dev-1", AigisSolution: new AigisSolution("ee99_SG", "c", "v", "s"))
        );
        Assert.Equal(WebLoginAttemptStatus.VerificationRequired, second.Status);
        Assert.Equal("act_1_SG", second.VerifyChallenge?.ActionTicket);
    }

    [Fact]
    public async Task LoadSessionAsync_ValidExpiredAndDisabledStatesWorkWithoutConsumingAttempts()
    {
        using var db = CreateDb();
        var accountService = new HoyolabAccountService(db, new DiscordUserService(db));
        var store = CreateStore();
        var session = await store.CreateSessionAsync(42UL, 99UL, "tok");
        var hoyolab = CreateHoyolabService(new RecordingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        var workflow = CreateWorkflow(store, hoyolab, accountService, new FakeNotifier(true));

        var validLoad = await workflow.LoadSessionAsync(session.SessionId);
        Assert.Equal(WebAuthStepStatus.PendingLogin, validLoad.Status);
        Assert.Equal(session.ExpiresAtUtc, validLoad.ExpiresAtUtc);

        // Read-only load must leave attempt counter at 0
        var stored = await store.GetSessionAsync(session.SessionId);
        Assert.NotNull(stored);
        Assert.Equal(0, stored.LoginAttempts);

        var expiredLoad = await workflow.LoadSessionAsync("nonexistent-session");
        Assert.Equal(WebAuthStepStatus.SessionExpired, expiredLoad.Status);

        var disabledWorkflow = CreateWorkflow(
            store,
            hoyolab,
            accountService,
            new FakeNotifier(true),
            new HoyolabWebAuthOptions { PublicBaseUrl = null }
        );
        var disabledLoad = await disabledWorkflow.LoadSessionAsync(session.SessionId);
        Assert.Equal(WebAuthStepStatus.Disabled, disabledLoad.Status);
    }

    [Fact]
    public async Task LoginAsync_SingleCharacterFlow_LinksConsumesSessionAndExposesNoSecrets()
    {
        using var db = CreateDb();
        var accountService = new HoyolabAccountService(db, new DiscordUserService(db));
        var store = CreateStore();
        var notifier = new FakeNotifier(true);
        var recordingLogger = new RecordingLogger<HoyolabWebAuthWorkflowService>();

        var handler = new RecordingHttpMessageHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("webLoginByPassword", StringComparison.Ordinal))
            {
                var resp = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"retcode":0,"message":"OK","data":{"user_info":{"aid":"777"}}}""", Encoding.UTF8, "application/json")
                };
                resp.Headers.Add("Set-Cookie", "ltuid_v2=777; Path=/");
                resp.Headers.Add("Set-Cookie", "ltoken_v2=v2_super_secret_token; Path=/");
                return resp;
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"retcode":0,"message":"OK","data":{"list":[{"game_id":2,"game_role_id":"800123456","nickname":"Traveler","level":60,"region":"os_asia","region_name":"Asia Server"}]}}""",
                    Encoding.UTF8,
                    "application/json"
                )
            };
        });

        var hoyolab = CreateHoyolabService(handler);
        var workflow = CreateWorkflow(store, hoyolab, accountService, notifier, logger: recordingLogger);
        var session = await store.CreateSessionAsync(42UL, 99UL, "tok");

        var result = await workflow.LoginAsync(session.SessionId, "user@example.com", "secret-pass");

        Assert.Equal(WebAuthStepStatus.Linked, result.Status);
        Assert.True(result.DiscordNotified);
        Assert.Equal(1, notifier.Calls);
        Assert.Equal("800123456", result.LinkedCharacter?.GameRoleId);

        var serialized = JsonSerializer.Serialize(result);
        Assert.DoesNotContain("v2_super_secret_token", serialized);
        Assert.DoesNotContain("secret-pass", serialized);
        Assert.DoesNotContain("user@example.com", serialized);

        foreach (var logMessage in recordingLogger.Messages)
        {
            Assert.DoesNotContain("v2_super_secret_token", logMessage);
            Assert.DoesNotContain("secret-pass", logMessage);
            Assert.DoesNotContain("user@example.com", logMessage);
        }

        // Replay must fail because session was consumed
        var replay = await workflow.LoginAsync(session.SessionId, "user@example.com", "secret-pass");
        Assert.Equal(WebAuthStepStatus.SessionExpired, replay.Status);
    }

    [Fact]
    public async Task CaptchaEmailOtpAndMultiCharacterSelection_WorkEndToEnd()
    {
        using var db = CreateDb();
        var accountService = new HoyolabAccountService(db, new DiscordUserService(db));
        await accountService.AddHoyolabAccountAsync(42UL, "old", "old_tok", "800111222", "os_asia");

        var store = CreateStore();
        var notifier = new FakeNotifier(true);
        var loginAttemptIndex = 0;

        var handler = new RecordingHttpMessageHandler(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path.EndsWith("webLoginByPassword", StringComparison.Ordinal))
            {
                loginAttemptIndex++;
                if (loginAttemptIndex == 1)
                {
                    var captchaResp = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("""{"data":null,"message":"NA","retcode":-3101}""", Encoding.UTF8, "application/json")
                    };
                    captchaResp.Headers.Add(
                        "X-Rpc-Aigis",
                        """{"session_id":"ee99_SG","mmt_type":1,"data":"{\"success\":1,\"gt\":\"9ce322\",\"challenge\":\"521840\",\"new_captcha\":1}"}"""
                    );
                    return captchaResp;
                }

                if (loginAttemptIndex == 2)
                {
                    Assert.True(req.Headers.Contains("x-rpc-aigis"));
                    var verifyResp = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("""{"data":null,"message":"New device","retcode":-3239}""", Encoding.UTF8, "application/json")
                    };
                    verifyResp.Headers.Add(
                        "X-Rpc-Verify",
                        """{"risk_ticket":"risk_1","verify_str":"{\"ticket\":\"act_1\",\"verify_type\":\"2\"}"}"""
                    );
                    return verifyResp;
                }

                Assert.True(req.Headers.Contains("x-rpc-verify"));
                Assert.False(req.Headers.Contains("x-rpc-aigis"));
                var resp = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"retcode":0,"message":"OK","data":{"user_info":{"aid":"888"}}}""", Encoding.UTF8, "application/json")
                };
                resp.Headers.Add("Set-Cookie", "ltuid_v2=888; Path=/");
                resp.Headers.Add("Set-Cookie", "ltoken_v2=v2_multi_tok; Path=/");
                return resp;
            }

            if (path.EndsWith("getActionTicketInfo", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"retcode":0,"message":"OK","data":{"account_info":{"email":"t***@example.com"}}}""", Encoding.UTF8, "application/json")
                };
            }

            if (path.EndsWith("createEmailCaptchaByActionTicket", StringComparison.Ordinal)
                || path.EndsWith("verifyActionTicketPartly", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"retcode":0,"message":"OK","data":{}}""", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"retcode":0,"message":"OK","data":{"list":[{"game_id":2,"game_role_id":"800111222","nickname":"Aether","level":60,"region":"os_asia","region_name":"Asia Server"},{"game_id":2,"game_role_id":"600333444","nickname":"Lumine","level":55,"region":"os_usa","region_name":"America Server"}]}}""",
                    Encoding.UTF8,
                    "application/json"
                )
            };
        });

        var hoyolab = CreateHoyolabService(handler);
        var workflow = CreateWorkflow(store, hoyolab, accountService, notifier);
        var session = await store.CreateSessionAsync(42UL, 99UL, "tok");

        var first = await workflow.LoginAsync(session.SessionId, "u@e.com", "pw");
        Assert.Equal(WebAuthStepStatus.CaptchaRequired, first.Status);
        Assert.Equal("ee99_SG", first.Challenge?.SessionId);

        var second = await workflow.LoginAsync(
            session.SessionId,
            "u@e.com",
            "pw",
            aigisSolution: new AigisSolution("ee99_SG", "c", "v", "s")
        );
        Assert.Equal(WebAuthStepStatus.VerificationRequired, second.Status);
        Assert.Equal("act_1", second.VerifyChallenge?.ActionTicket);

        var sendResult = await workflow.SendEmailOtpAsync(session.SessionId, "act_1");
        Assert.Equal(WebAuthStepStatus.OtpSent, sendResult.Status);
        Assert.Equal("t***@example.com", sendResult.MaskedEmail);

        var verifyResult = await workflow.VerifyEmailOtpAndLoginAsync(
            session.SessionId,
            "u@e.com",
            "pw",
            "risk_1",
            "act_1",
            "123456"
        );
        Assert.Equal(WebAuthStepStatus.CharacterSelectionRequired, verifyResult.Status);
        Assert.Equal(2, verifyResult.Characters?.Count);
        Assert.True(verifyResult.Characters!.Single(x => x.GameRoleId == "800111222").IsAlreadyLinked);

        // Reloading pending selection session preserves character options
        var reloadResult = await workflow.LoadSessionAsync(session.SessionId);
        Assert.Equal(WebAuthStepStatus.CharacterSelectionRequired, reloadResult.Status);
        Assert.Equal(2, reloadResult.Characters?.Count);

        var selectResult = await workflow.SelectCharacterAsync(session.SessionId, "600333444");
        Assert.Equal(WebAuthStepStatus.Linked, selectResult.Status);
        Assert.Equal("600333444", selectResult.LinkedCharacter?.GameRoleId);
        Assert.Null(await store.GetSessionAsync(session.SessionId));
    }

    [Fact]
    public async Task RateLimitsAndInvalidCredentials_RejectAsExpected()
    {
        using var db = CreateDb();
        var accountService = new HoyolabAccountService(db, new DiscordUserService(db));
        var options = CreateEnabledOptions(maxLoginAttemptsPerSession: 2, userRateLimitMaxAttempts: 5);
        var store = CreateStore(options);

        var handler = new RecordingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"data":null,"message":"NA","retcode":-3002}""", Encoding.UTF8, "application/json")
        });

        var workflow = CreateWorkflow(store, CreateHoyolabService(handler), accountService, new FakeNotifier(true), options);
        var session = await store.CreateSessionAsync(42UL, 99UL, "tok");

        var attempt1 = await workflow.LoginAsync(session.SessionId, "u@e.com", "wrong1");
        Assert.Equal(WebAuthStepStatus.Failed, attempt1.Status);
        Assert.Contains("Incorrect HoYoLAB", attempt1.Message);

        var attempt2 = await workflow.LoginAsync(session.SessionId, "u@e.com", "wrong2");
        Assert.Equal(WebAuthStepStatus.Failed, attempt2.Status);

        // 3rd attempt exceeds MaxLoginAttemptsPerSession=2 before calling HoYoLAB
        var attempt3 = await workflow.LoginAsync(session.SessionId, "u@e.com", "wrong3");
        Assert.Equal(WebAuthStepStatus.RateLimited, attempt3.Status);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public void LegacyPocAndMinimalApiEndpoints_AreRemovedFromMainAppAssembly()
    {
        var assembly = typeof(HoyolabWebAuthWorkflowService).Assembly;

        Assert.Null(assembly.GetType("GitcgNetCord.MainApp.Endpoints.HoyolabAuthPocEndpoints"));
        Assert.Null(assembly.GetType("GitcgNetCord.MainApp.Configuration.HoyolabAuthPocOptions"));
        Assert.Null(assembly.GetType("GitcgNetCord.MainApp.Endpoints.HoyolabWebAuthEndpoints"));
    }
}
