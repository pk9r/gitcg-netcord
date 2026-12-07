using System.Net;
using System.Text;
using System.Text.Json;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Endpoints;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Responses.GameRecordCard;
using HoyolabHttpClient.Responses.WebLoginByPassword;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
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
            .UseInMemoryDatabase($"WebAuthEndpoints_{Guid.NewGuid()}")
            .Options);

    private static HoyolabWebAuthSessionStore CreateStore(HoyolabWebAuthOptions? options = null)
    {
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        return new HoyolabWebAuthSessionStore(cache, Options.Create(options ?? new HoyolabWebAuthOptions()));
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
    public async Task HandleGetPageAsync_ValidSessionReturnsNoStoreAndBootstrap_ExpiredReturns410()
    {
        using var db = CreateDb();
        var accountService = new HoyolabAccountService(db, new DiscordUserService(db));
        var store = CreateStore();
        var session = await store.CreateSessionAsync(42UL, 99UL, "tok");

        var validContext = new DefaultHttpContext();
        var validResult = await HoyolabWebAuthEndpoints.HandleGetPageAsync(
            session.SessionId,
            store,
            accountService,
            validContext,
            CancellationToken.None
        );

        Assert.Contains("no-store", validContext.Response.Headers.CacheControl.ToString());
        var content = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult>(validResult);
        Assert.Equal("text/html; charset=utf-8", content.ContentType);
        Assert.Contains("Link HoYoLAB Account", content.ResponseContent);
        Assert.Contains(session.SessionId, content.ResponseContent);

        var expiredContext = new DefaultHttpContext();
        var expiredResult = await HoyolabWebAuthEndpoints.HandleGetPageAsync(
            "nonexistent-session",
            store,
            accountService,
            expiredContext,
            CancellationToken.None
        );
        var expiredContent = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.ContentHttpResult>(expiredResult);
        Assert.Equal(StatusCodes.Status410Gone, expiredContent.StatusCode);
        Assert.Contains("Expired", expiredContent.ResponseContent);
    }

    [Fact]
    public async Task HandleLoginAsync_SingleCharacterFlow_LinksConsumesSessionAndExposesNoSecrets()
    {
        using var db = CreateDb();
        var accountService = new HoyolabAccountService(db, new DiscordUserService(db));
        var store = CreateStore();
        var notifier = new FakeNotifier(true);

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
        var completion = new HoyolabWebAuthCompletionService(
            hoyolab,
            accountService,
            store,
            notifier,
            NullLogger<HoyolabWebAuthCompletionService>.Instance
        );

        var session = await store.CreateSessionAsync(42UL, 99UL, "tok");
        var httpContext = new DefaultHttpContext();

        var result = await HoyolabWebAuthEndpoints.HandleLoginAsync(
            new HoyolabWebAuthEndpoints.WebAuthLoginRequest(session.SessionId, "user@example.com", "secret-pass"),
            store,
            hoyolab,
            completion,
            NullLoggerFactory.Instance,
            httpContext,
            CancellationToken.None
        );

        Assert.Contains("no-store", httpContext.Response.Headers.CacheControl.ToString());
        var ok = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.Ok<HoyolabWebAuthEndpoints.WebAuthApiResponse>>(result);
        Assert.Equal("Linked", ok.Value!.Status);
        Assert.True(ok.Value.DiscordNotified);
        Assert.Equal("800123456", ok.Value.LinkedCharacter?.GameRoleId);

        var serialized = JsonSerializer.Serialize(ok.Value);
        Assert.DoesNotContain("v2_super_secret_token", serialized);
        Assert.DoesNotContain("secret-pass", serialized);

        // Replay must fail with 404 SessionExpired
        var replayResult = await HoyolabWebAuthEndpoints.HandleLoginAsync(
            new HoyolabWebAuthEndpoints.WebAuthLoginRequest(session.SessionId, "user@example.com", "secret-pass"),
            store,
            hoyolab,
            completion,
            NullLoggerFactory.Instance,
            new DefaultHttpContext(),
            CancellationToken.None
        );
        var replayJson = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.JsonHttpResult<HoyolabWebAuthEndpoints.WebAuthApiResponse>>(replayResult);
        Assert.Equal(StatusCodes.Status404NotFound, replayJson.StatusCode);
        Assert.Equal("SessionExpired", replayJson.Value?.Status);
    }

    [Fact]
    public async Task HandleSendAndVerifyEmailOtp_AndMultiCharacterSelection_WorkEndToEnd()
    {
        using var db = CreateDb();
        var accountService = new HoyolabAccountService(db, new DiscordUserService(db));
        await accountService.AddHoyolabAccountAsync(42UL, "old", "old_tok", "800111222", "os_asia");

        var store = CreateStore();
        var notifier = new FakeNotifier(true);

        var handler = new RecordingHttpMessageHandler(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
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

            if (path.EndsWith("webLoginByPassword", StringComparison.Ordinal))
            {
                var resp = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"retcode":0,"message":"OK","data":{"user_info":{"aid":"888"}}}""", Encoding.UTF8, "application/json")
                };
                resp.Headers.Add("Set-Cookie", "ltuid_v2=888; Path=/");
                resp.Headers.Add("Set-Cookie", "ltoken_v2=v2_multi_tok; Path=/");
                return resp;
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
        var completion = new HoyolabWebAuthCompletionService(
            hoyolab,
            accountService,
            store,
            notifier,
            NullLogger<HoyolabWebAuthCompletionService>.Instance
        );
        var session = await store.CreateSessionAsync(42UL, 99UL, "tok");

        var sendResult = await HoyolabWebAuthEndpoints.HandleSendEmailOtpAsync(
            new HoyolabWebAuthEndpoints.WebAuthSendEmailOtpRequest(session.SessionId, "act_1"),
            store,
            hoyolab,
            NullLoggerFactory.Instance,
            new DefaultHttpContext(),
            CancellationToken.None
        );
        var sendOk = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.Ok<HoyolabWebAuthEndpoints.WebAuthApiResponse>>(sendResult);
        Assert.Equal("OtpSent", sendOk.Value!.Status);
        Assert.Equal("t***@example.com", sendOk.Value.MaskedEmail);

        var verifyResult = await HoyolabWebAuthEndpoints.HandleVerifyEmailOtpAsync(
            new HoyolabWebAuthEndpoints.WebAuthVerifyEmailOtpRequest(session.SessionId, "u@e.com", "pw", "risk_1", "act_1", "123456"),
            store,
            hoyolab,
            completion,
            NullLoggerFactory.Instance,
            new DefaultHttpContext(),
            CancellationToken.None
        );
        var verifyOk = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.Ok<HoyolabWebAuthEndpoints.WebAuthApiResponse>>(verifyResult);
        Assert.Equal("CharacterSelectionRequired", verifyOk.Value!.Status);
        Assert.Equal(2, verifyOk.Value.Characters?.Count);
        Assert.True(verifyOk.Value.Characters!.Single(x => x.GameRoleId == "800111222").IsAlreadyLinked);

        var selectResult = await HoyolabWebAuthEndpoints.HandleSelectCharacterAsync(
            new HoyolabWebAuthEndpoints.WebAuthSelectCharacterRequest(session.SessionId, "600333444"),
            completion,
            new DefaultHttpContext(),
            CancellationToken.None
        );
        var selectOk = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.Ok<HoyolabWebAuthEndpoints.WebAuthApiResponse>>(selectResult);
        Assert.Equal("Linked", selectOk.Value!.Status);
        Assert.Equal("600333444", selectOk.Value.LinkedCharacter?.GameRoleId);
        Assert.Null(await store.GetSessionAsync(session.SessionId));
    }

    [Fact]
    public void LegacyPocEndpointsAndOptions_AreRemovedFromMainAppAssembly()
    {
        var assembly = typeof(HoyolabWebAuthEndpoints).Assembly;

        Assert.Null(assembly.GetType("GitcgNetCord.MainApp.Endpoints.HoyolabAuthPocEndpoints"));
        Assert.Null(assembly.GetType("GitcgNetCord.MainApp.Configuration.HoyolabAuthPocOptions"));
    }
}
