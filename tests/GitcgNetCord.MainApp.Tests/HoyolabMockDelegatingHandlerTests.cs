using System.Net;
using System.Net.Http.Json;
using System.Text;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class HoyolabMockDelegatingHandlerTests
{
    [Theory]
    [InlineData("https://sg-act-public-api.hoyolab.com/event/game_record/card/wapi/getGameRecordCard?uid=90000001")]
    [InlineData("https://sg-act-public-api.hoyolab.com/event/game_record/genshin/api/gcg/basicInfo?server=os_asia&role_id=800000001")]
    [InlineData("https://sg-act-public-api.hoyolab.com/event/game_record/genshin/api/gcg/cardList?server=os_asia&role_id=800000001")]
    [InlineData("https://sg-act-public-api.hoyolab.com/event/game_record/genshin/api/gcg/deckList?server=os_asia&role_id=800000001")]
    [InlineData("https://sg-act-public-api.hoyolab.com/event/game_record/genshin/api/gcg/matchList?server=os_asia&role_id=800000001")]
    [InlineData("https://sg-act-public-api.hoyolab.com/event/cardsquare/roles?lang=en-us")]
    public async Task SendAsync_WithMockCookieInNonProduction_ReturnsSyntheticResponseWithoutCallingInner(string url)
    {
        var inner = new RecordingHandler();
        var handler = new MockHoyolabDelegatingHandler(
            Options.Create(new HoyolabMockOptions { Enabled = true }),
            isProduction: false
        )
        {
            InnerHandler = inner
        };

        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Cookie", "ltuid_v2=90000001; ltoken_v2=mock-e2e-token");

        using var response = await client.SendAsync(request);
        var payload = await response.Content.ReadFromJsonAsync<RetcodeEnvelope>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(payload);
        Assert.Equal(0, payload.Retcode);
        Assert.Equal(0, inner.CallCount);
    }

    [Fact]
    public async Task SendAsync_WithRealCookieInNonProduction_ForwardsToInnerHandler()
    {
        var inner = new RecordingHandler();
        var handler = new MockHoyolabDelegatingHandler(
            Options.Create(new HoyolabMockOptions { Enabled = true }),
            isProduction: false
        )
        {
            InnerHandler = inner
        };

        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "https://sg-act-public-api.hoyolab.com/event/game_record/genshin/api/gcg/basicInfo?server=os_asia&role_id=12345"
        );
        request.Headers.Add("Cookie", "ltuid_v2=12345; ltoken_v2=real_live_token_value");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(1, inner.CallCount);
    }

    [Fact]
    public async Task SendAsync_InProductionEvenWhenEnabled_AlwaysForwardsToInnerHandler()
    {
        var inner = new RecordingHandler();
        var handler = new MockHoyolabDelegatingHandler(
            Options.Create(new HoyolabMockOptions { Enabled = true }),
            isProduction: true
        )
        {
            InnerHandler = inner
        };

        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "https://sg-act-public-api.hoyolab.com/event/game_record/card/wapi/getGameRecordCard?uid=90000001"
        );
        request.Headers.Add("Cookie", "ltuid_v2=90000001; ltoken_v2=mock-e2e-token");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(1, inner.CallCount);
    }

    [Fact]
    public async Task SendAsync_WhenDisabledInNonProduction_ForwardsToInnerHandler()
    {
        var inner = new RecordingHandler();
        var handler = new MockHoyolabDelegatingHandler(
            Options.Create(new HoyolabMockOptions { Enabled = false }),
            isProduction: false
        )
        {
            InnerHandler = inner
        };

        using var client = new HttpClient(handler);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "https://sg-act-public-api.hoyolab.com/event/game_record/card/wapi/getGameRecordCard?uid=90000001"
        );
        request.Headers.Add("Cookie", "ltuid_v2=90000001; ltoken_v2=mock-e2e-token");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(1, inner.CallCount);
    }

    private sealed record RetcodeEnvelope(int Retcode, string Message);

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = new StringContent("{\"retcode\":0,\"message\":\"live\"}", Encoding.UTF8, "application/json")
            });
        }
    }
}
