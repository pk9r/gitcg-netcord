using System.Net;
using System.Text;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Extensions;
using HoyolabHttpClient.Mock;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class HoyolabMockTests
{
    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "GitcgNetCord.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class RecordingPrimaryHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        public List<Uri?> RequestedUris { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestedUris.Add(request.RequestUri);
            return Task.FromResult(responder(request));
        }
    }

    private static (HoyolabHttpClientService Service, RecordingPrimaryHandler PrimaryHandler) BuildClientService(
        string environmentName,
        bool mockEnabled,
        string mockToken = "dev-mock-token")
    {
        var primaryHandler = new RecordingPrimaryHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("""{"retcode":-100,"message":"Passed through to upstream"}""", Encoding.UTF8, "application/json")
            });

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HoyolabMock:Enabled"] = mockEnabled.ToString(),
                ["HoyolabMock:MockToken"] = mockToken,
                ["HoyolabMock:MockHoyolabUserId"] = "900000001",
                ["HoyolabMock:MockGameRoleId"] = "800000001",
                ["HoyolabMock:MockRegion"] = "os_asia",
                ["HoyolabMock:MockNickname"] = "MockTraveler"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton<IHostEnvironment>(new StubHostEnvironment(environmentName));
        services.AddLogging();
        services.AddHoyolabHttpClient();
        services.AddHttpClient("HoyolabHttpClient")
            .ConfigurePrimaryHttpMessageHandler(() => primaryHandler);
        services.AddHttpClient<HoyolabHttpClientService>()
            .ConfigurePrimaryHttpMessageHandler(() => primaryHandler);

        var provider = services.BuildServiceProvider();
        return (provider.GetRequiredService<HoyolabHttpClientService>(), primaryHandler);
    }

    [Fact]
    public async Task ProductionEnvironment_NeverInvokesMockInterception_EvenWhenEnabled()
    {
        var (service, primaryHandler) = BuildClientService(Environments.Production, mockEnabled: true);
        var mockAuth = new HoyolabAuthorize("900000001", "dev-mock-token");

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.GetGcgBasicInfoAsync("os_asia", "800000001", mockAuth));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Single(primaryHandler.RequestedUris);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Staging")]
    public async Task NonProduction_WithMockToken_ReturnsValidPayloadsForAllSupportedEndpoints(string environmentName)
    {
        var (service, primaryHandler) = BuildClientService(environmentName, mockEnabled: true);
        var mockAuth = new HoyolabAuthorize("900000001", "dev-mock-token");

        var basicInfo = await service.GetGcgBasicInfoAsync("os_asia", "800000001", mockAuth);
        Assert.Equal("MockTraveler", basicInfo.Nickname);
        Assert.NotEmpty(basicInfo.Replays);

        var cardList = await service.GetGcgCardListAsync("os_asia", "800000001", authorize: mockAuth);
        Assert.Equal("MockTraveler", cardList.Stats.Nickname);
        Assert.Contains(cardList.CardList, c => c.CardType == "CardTypeCharacter" && c.UseCount > 0);
        Assert.Contains(cardList.CardList, c => c.CardType != "CardTypeCharacter" && c.UseCount > 0);

        var matchList = await service.GetGcgMatchListAsync("os_asia", "800000001", mockAuth);
        Assert.NotEmpty(matchList.RecentMatches);

        var deckList = await service.GetDeckListAsync(mockAuth, "800000001", "os_asia");
        Assert.Equal("800000001", deckList.RoleId);
        Assert.NotEmpty(deckList.DeckList);

        var gameRecord = await service.GetGameRecordCardAsync(mockAuth);
        Assert.Contains(gameRecord.List, r => r.GameId == 2 && r.GameRoleId == "800000001");

        Assert.Empty(primaryHandler.RequestedUris);
    }

    [Fact]
    public async Task NonProduction_WithNonMockToken_PassesThroughToInnerHandler()
    {
        var (service, primaryHandler) = BuildClientService(Environments.Staging, mockEnabled: true);
        var realAuth = new HoyolabAuthorize("123456", "real-user-ltoken-v2");

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.GetGcgCardListAsync("os_asia", "812345678", authorize: realAuth));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Single(primaryHandler.RequestedUris);
        Assert.Contains("gcg/cardList", primaryHandler.RequestedUris[0]!.ToString());
    }
}
