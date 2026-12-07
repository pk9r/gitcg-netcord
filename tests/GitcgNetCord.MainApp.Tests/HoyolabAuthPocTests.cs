using System.Net;
using System.Text;
using System.Text.Json;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.MainApp.Endpoints;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Responses.WebLoginByPassword;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class HoyolabAuthPocTests
{
    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "GitcgNetCord.MainApp";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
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

    private static HoyolabHttpClientService CreateService(HttpMessageHandler handler)
    {
        var primaryClient = new HttpClient(handler, disposeHandler: false);
        var factory = new SingleHandlerHttpClientFactory(handler);
        return new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            primaryClient,
            factory
        );
    }

    [Fact]
    public void IsPocEnabled_FollowsEnvironmentAndExplicitOverride()
    {
        var devEnv = new StubHostEnvironment(Environments.Development);
        var prodEnv = new StubHostEnvironment(Environments.Production);

        Assert.True(HoyolabAuthPocEndpoints.IsPocEnabled(devEnv, new HoyolabAuthPocOptions()));
        Assert.False(HoyolabAuthPocEndpoints.IsPocEnabled(prodEnv, new HoyolabAuthPocOptions()));

        Assert.False(HoyolabAuthPocEndpoints.IsPocEnabled(devEnv, new HoyolabAuthPocOptions { Enabled = false }));
        Assert.True(HoyolabAuthPocEndpoints.IsPocEnabled(prodEnv, new HoyolabAuthPocOptions { Enabled = true }));
    }

    [Fact]
    public void AigisChallengeTryParse_ParsesGeetestV3Envelope()
    {
        const string header =
            """{"session_id":"abc_SG","mmt_type":1,"data":"{\"success\":1,\"gt\":\"gt123\",\"challenge\":\"ch456\",\"new_captcha\":1}"}""";

        var parsed = AigisChallengeResult.TryParse(header);

        Assert.NotNull(parsed);
        Assert.Equal("abc_SG", parsed.SessionId);
        Assert.Equal(1, parsed.MmtType);
        Assert.NotNull(parsed.GeetestV3);
        Assert.Equal("gt123", parsed.GeetestV3.Gt);
        Assert.Equal("ch456", parsed.GeetestV3.Challenge);
        Assert.Equal(1, parsed.GeetestV3.Success);
        Assert.Equal(1, parsed.GeetestV3.NewCaptcha);
    }

    [Fact]
    public void AigisSolutionToHeaderValue_EncodesSessionAndBase64Json()
    {
        var solution = new AigisSolution("sess_1", "c_1", "v_1", "s_1");

        var header = solution.ToHeaderValue();
        var parts = header.Split(';', 2);

        Assert.Equal(2, parts.Length);
        Assert.Equal("sess_1", parts[0]);

        var decodedJson = Encoding.UTF8.GetString(Convert.FromBase64String(parts[1]));
        using var doc = JsonDocument.Parse(decodedJson);
        Assert.Equal("c_1", doc.RootElement.GetProperty("geetest_challenge").GetString());
        Assert.Equal("v_1", doc.RootElement.GetProperty("geetest_validate").GetString());
        Assert.Equal("s_1", doc.RootElement.GetProperty("geetest_seccode").GetString());
    }

    [Fact]
    public async Task WebLoginByPasswordAttemptAsync_ReturnsCaptchaRequired_AndTargetsSgPublicApi()
    {
        var handler = new RecordingHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"data":null,"message":"NA","retcode":-3101}""", Encoding.UTF8, "application/json")
            };
            response.Headers.Add(
                "X-Rpc-Aigis",
                """{"session_id":"ee99_SG","mmt_type":1,"data":"{\"success\":1,\"gt\":\"9ce322\",\"challenge\":\"521840\",\"new_captcha\":1}"}"""
            );
            response.Headers.Add("X-Trace-Id", "trace-123");
            return response;
        });

        var service = CreateService(handler);

        var result = await service.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest("user@example.com", "secret", DeviceId: "device-abc")
        );

        Assert.Equal(WebLoginAttemptStatus.CaptchaRequired, result.Status);
        Assert.Equal(-3101, result.Retcode);
        Assert.NotNull(result.Challenge);
        Assert.Equal("ee99_SG", result.Challenge.SessionId);
        Assert.Equal("9ce322", result.Challenge.GeetestV3?.Gt);
        Assert.Equal("trace-123", result.DiagnosticHeaders["X-Trace-Id"]);

        var sent = Assert.Single(handler.Requests);
        Assert.Equal("https://sg-public-api.hoyolab.com/account/ma-passport/api/webLoginByPassword", sent.RequestUri?.ToString());
        Assert.Equal("device-abc", sent.Headers.GetValues("x-rpc-device_id").Single());
    }

    [Fact]
    public async Task WebLoginByPasswordAttemptAsync_ReturnsSucceeded_WithCookiesAndAigisHeader()
    {
        var handler = new RecordingHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"retcode":0,"message":"OK","data":{"user_info":{"aid":"123456"}}}""", Encoding.UTF8, "application/json")
            };
            response.Headers.Add("Set-Cookie", "ltuid_v2=123456; Path=/; HttpOnly");
            response.Headers.Add("Set-Cookie", "ltoken_v2=v2_secret_token_value; Path=/; HttpOnly");
            return response;
        });

        var service = CreateService(handler);

        var result = await service.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest(
                "user@example.com",
                "secret",
                AigisSolution: new AigisSolution("sess_9", "c", "v", "s")
            )
        );

        Assert.Equal(WebLoginAttemptStatus.Succeeded, result.Status);
        Assert.NotNull(result.Authorize);
        Assert.Equal("123456", result.Authorize.HoyolabUserId);
        Assert.Equal("v2_secret_token_value", result.Authorize.Token);
        Assert.DoesNotContain("Set-Cookie", result.DiagnosticHeaders.Keys);

        var sent = Assert.Single(handler.Requests);
        Assert.True(sent.Headers.TryGetValues("x-rpc-aigis", out var aigisSent));
        Assert.StartsWith("sess_9;", aigisSent.Single());
    }

    [Fact]
    public async Task WebLoginByPasswordAttemptAsync_DetectsVerificationRequired()
    {
        var handler = new RecordingHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"retcode":-3205,"message":"Risk verification required","data":{"action_ticket":"ticket_1"}}""",
                Encoding.UTF8,
                "application/json"
            )
        });

        var service = CreateService(handler);

        var result = await service.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest("user@example.com", "secret")
        );

        Assert.Equal(WebLoginAttemptStatus.VerificationRequired, result.Status);
        Assert.Equal(-3205, result.Retcode);
    }

    [Fact]
    public async Task HandleLoginAttemptAsync_MasksTokenAndVerifiesGameRecords()
    {
        var handler = new RecordingHttpMessageHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("webLoginByPassword", StringComparison.Ordinal))
            {
                var loginResp = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"retcode":0,"message":"OK","data":{"user_info":{"aid":"777"}}}""", Encoding.UTF8, "application/json")
                };
                loginResp.Headers.Add("Set-Cookie", "ltuid_v2=777; Path=/");
                loginResp.Headers.Add("Set-Cookie", "ltoken_v2=v2_abcdefghijklmnop; Path=/");
                loginResp.Headers.Add("Set-Cookie", "cookie_token_v2=v2_cookie_secret; Path=/");
                return loginResp;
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

        var service = CreateService(handler);
        var httpContext = new DefaultHttpContext();

        var result = await HoyolabAuthPocEndpoints.HandleLoginAttemptAsync(
            new HoyolabAuthPocEndpoints.PocLoginAttemptRequest("user@example.com", "secret", "dev-1", null),
            service,
            NullLoggerFactory.Instance,
            httpContext,
            CancellationToken.None
        );

        var okResult = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.Ok<HoyolabAuthPocEndpoints.PocLoginAttemptResponse>>(result);
        var body = okResult.Value!;
        Assert.Equal("Succeeded", body.Status);
        Assert.NotNull(body.SuccessResult);
        Assert.Equal("777", body.SuccessResult.HoyolabUserId);
        Assert.DoesNotContain("v2_abcdefghijklmnop", body.SuccessResult.MaskedToken);
        Assert.Equal("v2_abcdefghijklmnop", body.SuccessResult.FullToken);
        Assert.Equal("v2_cookie_secret", body.SuccessResult.Cookies["cookie_token_v2"]);
        Assert.Contains("ltoken_v2=v2_abcdefghijklmnop", body.SuccessResult.CookieHeader);
        Assert.True(body.SuccessResult.GameRecordVerified);
        var character = Assert.Single(body.SuccessResult.GenshinCharacters);
        Assert.Equal("800123456", character.GameRoleId);
    }

    [Fact]
    public void RiskVerifyChallengeTryParse_ParsesVerifyHeader()
    {
        const string header =
            """{"risk_ticket":"risk_123_SG","verify_str":"{\"ticket\":\"act_456_SG\",\"verify_type\":\"2\"}"}""";

        var parsed = RiskVerifyChallenge.TryParse(header);

        Assert.NotNull(parsed);
        Assert.Equal("risk_123_SG", parsed.RiskTicket);
        Assert.Equal("act_456_SG", parsed.ActionTicket);
        Assert.Equal("2", parsed.VerifyType);
    }

    [Fact]
    public void RiskVerifySolutionToHeaderValue_SerializesRiskTicket()
    {
        var header = new RiskVerifySolution("risk_123_SG").ToHeaderValue();

        using var doc = JsonDocument.Parse(header);
        Assert.Equal("risk_123_SG", doc.RootElement.GetProperty("risk_ticket").GetString());
    }

    [Fact]
    public async Task WebLoginByPasswordAttemptAsync_Parses3239AndVerifyHeader()
    {
        var handler = new RecordingHttpMessageHandler(_ =>
        {
            var resp = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"data":null,"message":"You are logging in on a new device.","retcode":-3239}""",
                    Encoding.UTF8,
                    "application/json"
                )
            };
            resp.Headers.Add(
                "X-Rpc-Verify",
                """{"risk_ticket":"risk_1_SG","verify_str":"{\"ticket\":\"act_1_SG\",\"verify_type\":\"2\"}"}"""
            );
            return resp;
        });

        var service = CreateService(handler);
        var result = await service.WebLoginByPasswordAttemptAsync(
            new WebLoginByPasswordRequest("user@example.com", "secret")
        );

        Assert.Equal(WebLoginAttemptStatus.VerificationRequired, result.Status);
        Assert.Equal(-3239, result.Retcode);
        Assert.NotNull(result.VerifyChallenge);
        Assert.Equal("risk_1_SG", result.VerifyChallenge.RiskTicket);
        Assert.Equal("act_1_SG", result.VerifyChallenge.ActionTicket);
        Assert.Equal("2", result.VerifyChallenge.VerifyType);
    }

    [Fact]
    public async Task HandleVerifyEmailOtpAsync_VerifiesOtpAndRetriesLoginWithRiskTicket()
    {
        var handler = new RecordingHttpMessageHandler(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path.EndsWith("verifyActionTicketPartly", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"retcode":0,"message":"OK","data":{}}""", Encoding.UTF8, "application/json")
                };
            }

            if (path.EndsWith("webLoginByPassword", StringComparison.Ordinal))
            {
                Assert.True(req.Headers.TryGetValues("x-rpc-verify", out var verifyVals));
                Assert.Contains("risk_xyz_SG", verifyVals.Single());
                Assert.False(req.Headers.Contains("x-rpc-aigis"));

                var loginResp = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"retcode":0,"message":"OK","data":{"user_info":{"aid":"999"}}}""", Encoding.UTF8, "application/json")
                };
                loginResp.Headers.Add("Set-Cookie", "ltuid_v2=999; Path=/");
                loginResp.Headers.Add("Set-Cookie", "ltoken_v2=v2_verified_token_12345; Path=/");
                return loginResp;
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"retcode":0,"message":"OK","data":{"list":[{"game_id":2,"game_role_id":"800999888","nickname":"Lumine","level":60,"region":"os_asia","region_name":"Asia Server"}]}}""",
                    Encoding.UTF8,
                    "application/json"
                )
            };
        });

        var service = CreateService(handler);
        var httpContext = new DefaultHttpContext();

        var result = await HoyolabAuthPocEndpoints.HandleVerifyEmailOtpAsync(
            new HoyolabAuthPocEndpoints.PocVerifyEmailOtpRequest(
                "user@example.com",
                "secret",
                "dev-1",
                "risk_xyz_SG",
                "act_xyz_SG",
                "123456"
            ),
            service,
            NullLoggerFactory.Instance,
            httpContext,
            CancellationToken.None
        );

        var okResult = Assert.IsType<Microsoft.AspNetCore.Http.HttpResults.Ok<HoyolabAuthPocEndpoints.PocLoginAttemptResponse>>(result);
        var body = okResult.Value!;
        Assert.Equal("Succeeded", body.Status);
        Assert.NotNull(body.SuccessResult);
        Assert.Equal("999", body.SuccessResult.HoyolabUserId);
        Assert.True(body.SuccessResult.GameRecordVerified);
        Assert.Equal("800999888", Assert.Single(body.SuccessResult.GenshinCharacters).GameRoleId);
    }
}
