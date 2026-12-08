using System.Net;
using System.Text;
using System.Text.Json;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Models;
using HoyolabHttpClient.Responses;
using HoyolabHttpClient.Responses.GcgCardList;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class VersionSnapshotWorkerTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(handler(request));
        }
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static HttpResponseMessage CreateCardListResponse(int totalGames, int totalWins)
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
                    new Card { Id = 1, Name = "Char 1", CardType = "CardTypeCharacter", UseCount = totalGames, Proficiency = totalWins },
                    new Card { Id = 2, Name = "Char 2", CardType = "CardTypeCharacter", UseCount = totalGames, Proficiency = totalWins },
                    new Card { Id = 3, Name = "Char 3", CardType = "CardTypeCharacter", UseCount = totalGames, Proficiency = totalWins }
                ]
            }
        };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(response), Encoding.UTF8, "application/json")
        };
    }

    private static VersionSnapshotWorker CreateWorker(AppDbContext dbContext, StubHttpMessageHandler handler)
    {
        var services = new ServiceCollection();
        services.AddSingleton(dbContext);
        services.AddScoped<GameVersionService>();
        services.AddScoped<CardSnapshotService>();
        var httpClient = new HttpClient(handler, disposeHandler: false);
        services.AddSingleton(new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            httpClient,
            new StubHttpClientFactory(handler)
        ));

        var provider = services.BuildServiceProvider();
        return new VersionSnapshotWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<VersionSnapshotWorker>.Instance
        );
    }

    [Fact]
    public async Task ProcessDueVersionsAsync_NonActiveAccountAndSharedGameUid_DeduplicatesWithFallback()
    {
        var dbName = $"VersionSnapshotWorkerTests_{Guid.NewGuid()}";
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        await using var dbContext = new AppDbContext(options);

        dbContext.GameVersions.Add(new GameVersion
        {
            Id = 1,
            VersionNumber = "5.8",
            Name = "Version 5.8",
            ReleaseDate = DateTimeOffset.UtcNow.AddMinutes(-10),
            IsProcessed = false
        });

        var nonActiveUid = "800111222";
        var sharedUid = "800333444";

        var activeAccount = new HoyolabAccount
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
            DiscordUserId = 1001UL,
            HoyolabUserId = "1",
            Token = "tok-shared-fail",
            GameRoleId = sharedUid,
            Region = "os_asia"
        };
        var secondSharedLink = new HoyolabAccount
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000002"),
            DiscordUserId = 1002UL,
            HoyolabUserId = "2",
            Token = "tok-shared-ok",
            GameRoleId = sharedUid,
            Region = "os_asia"
        };
        var nonActiveAccount = new HoyolabAccount
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000003"),
            DiscordUserId = 1001UL,
            HoyolabUserId = "3",
            Token = "tok-non-active",
            GameRoleId = nonActiveUid,
            Region = "os_euro"
        };

        dbContext.HoyolabAccounts.AddRange(activeAccount, secondSharedLink, nonActiveAccount);
        dbContext.ActiveHoyolabAccounts.Add(new ActiveHoyolabAccount
        {
            DiscordUserId = 1001UL,
            HoyolabAccountId = activeAccount.Id
        });
        await dbContext.SaveChangesAsync();

        var handler = new StubHttpMessageHandler(req =>
        {
            var cookie = req.Headers.TryGetValues("Cookie", out var vals) ? string.Join(";", vals) : string.Empty;
            if (cookie.Contains("tok-shared-fail", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            }
            return CreateCardListResponse(25, 16);
        });

        var worker = CreateWorker(dbContext, handler);
        await worker.ProcessDueVersionsAsync(CancellationToken.None);

        var snapshots = await dbContext.CardSnapshots
            .OrderBy(x => x.GameUid)
            .ToListAsync();

        Assert.Equal(2, snapshots.Count);
        Assert.Equal(nonActiveUid, snapshots[0].GameUid);
        Assert.Null(snapshots[0].DiscordUserId);
        Assert.Equal("5.8", snapshots[0].Name);
        Assert.Equal(SnapshotType.GameVersion, snapshots[0].SnapshotType);

        Assert.Equal(sharedUid, snapshots[1].GameUid);
        Assert.Null(snapshots[1].DiscordUserId);
        Assert.Equal("5.8", snapshots[1].Name);

        // 1 failure + 1 fallback success for sharedUid + 1 success for nonActiveUid
        Assert.Equal(3, handler.CallCount);

        var version = await dbContext.GameVersions.SingleAsync();
        Assert.True(version.IsProcessed);
    }
}
