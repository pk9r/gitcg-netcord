using System.Net;
using System.Text;
using System.Text.Json;
using GitcgNetCord.MainApp.Commands.Preconditions;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Extensions;
using GitcgNetCord.MainApp.Extensions;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;
using GitcgNetCord.MainApp.Infrastructure.HoyolabServices;
using GitcgNetCord.Core.Models;
using GitcgNetCord.MainApp.Models;
using HoyolabHttpClient;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Models;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetCord;
using NetCord.Services;
using Xunit;
using CardRolesData = HoyolabHttpClient.Responses.CardRoles.Data;
using CardRolesResponse = HoyolabHttpClient.Responses.CardRoles.Response;
using HoyolabRole = HoyolabHttpClient.Models.Role;

namespace GitcgNetCord.MainApp.Tests;

public class ApplicationEmojiManagementTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static HybridCache CreateMemoryHybridCache()
    {
        var services = new ServiceCollection();
        services.AddDistributedMemoryCache();
        services.AddHybridCache();
        return services.BuildServiceProvider().GetRequiredService<HybridCache>();
    }

    [Fact]
    public void GetUniqueSystemEmojiTargets_DeduplicatesAlignedUrls_WhilePreservingLookupForBothUrls()
    {
        Assert.Equal("aligned", HoyolabSharedUtils.UrlToEmojis[HoyolabSharedUtils.TruncatedAlignedIconUrl]);
        Assert.Equal("aligned", HoyolabSharedUtils.UrlToEmojis[HoyolabSharedUtils.FullAlignedIconUrl]);

        var targets = HoyolabSharedUtils.GetUniqueSystemEmojiTargets();

        var alignedTargets = targets.Where(t => t.EmojiName == "aligned").ToList();
        Assert.Single(alignedTargets);
        Assert.Equal(HoyolabSharedUtils.FullAlignedIconUrl, alignedTargets[0].IconUrl);
        Assert.Equal(targets.Count, targets.Select(t => t.EmojiName).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void BuildSafeEmojiMap_WithDuplicateEmojiNames_KeepsFirstEntryWithoutThrowing()
    {
        var map = ApplicationEmojiCacheService.BuildSafeEmojiMap(
        [
            ("aligned", "<:aligned:111>"),
            ("aligned", "<:aligned:222>"),
            ("1101", "<:1101:333>")
        ]);

        Assert.Equal(2, map.Count);
        Assert.Equal("<:aligned:111>", map["aligned"]);
        Assert.Equal("<:1101:333>", map["1101"]);
    }

    [Fact]
    public async Task InvalidateAsync_EvictsEmojiAndCardRoleCaches_SoSubsequentReadsResolveNewCharacters()
    {
        var cache = CreateMemoryHybridCache();

        var roleCalls = 0;
        var handler = new StubHttpMessageHandler(_ =>
        {
            roleCalls++;
            var roles = roleCalls == 1
                ? new List<HoyolabRole> { new() { Basic = new Basic { ItemId = 1101, Name = "Ganyu", IconSmall = "https://img/1101.png" } } }
                : new List<HoyolabRole>
                {
                    new() { Basic = new Basic { ItemId = 1101, Name = "Ganyu", IconSmall = "https://img/1101.png" } },
                    new() { Basic = new Basic { ItemId = 1409, Name = "NewChar", IconSmall = "https://img/1409.png" } }
                };

            var payload = new CardRolesResponse
            {
                Retcode = 0,
                Message = "OK",
                Data = new CardRolesData { Roles = roles }
            };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
        });

        var hoyolab = new HoyolabHttpClientService(
            Options.Create(new HoyolabHttpClientOptions()),
            new HttpClient(handler) { BaseAddress = new Uri("https://sg-act-public-api.hoyolab.com") },
            new StubHttpClientFactory(handler)
        );
        var roleService = new HoyolabCardRoleService(hoyolab, cache);

        var emojiFetchCount = 0;
        var emojiService = new ApplicationEmojiCacheService(
            cache,
            NullLogger<ApplicationEmojiCacheService>.Instance,
            _ =>
            {
                emojiFetchCount++;
                var map = emojiFetchCount == 1
                    ? new Dictionary<string, string> { ["1101"] = "<:1101:1>" }
                    : new Dictionary<string, string> { ["1101"] = "<:1101:1>", ["1409"] = "<:1409:2>" };
                return Task.FromResult(map);
            },
            roleService
        );

        var initialRoles = await roleService.GetCardRolesAsync("en-us");
        var initialEmojis = await emojiService.GetEmojiMapAsync();
        Assert.Single(initialRoles.Roles);
        Assert.Equal(":question:", MatchNotificationDeliveryService.FormatLineupEmojis([1409], initialEmojis));

        // Cached reads do not re-fetch before invalidation
        await roleService.GetCardRolesAsync("en-us");
        await emojiService.GetEmojiMapAsync();
        Assert.Equal(1, roleCalls);
        Assert.Equal(1, emojiFetchCount);

        await emojiService.InvalidateAsync();

        var refreshedRoles = await roleService.GetCardRolesAsync("en-us");
        var refreshedEmojis = await emojiService.GetEmojiMapAsync();
        Assert.Equal(2, roleCalls);
        Assert.Equal(2, emojiFetchCount);
        Assert.Equal(2, refreshedRoles.Roles.Count);
        Assert.Equal("<:1409:2>", MatchNotificationDeliveryService.FormatLineupEmojis([1409], refreshedEmojis));

        var dailyEmbed = DailyReportDeliveryService.BuildDailyReportEmbed(
            new HoyolabAccount { Id = Guid.NewGuid(), GameRoleId = "800000001", Region = "os_asia" },
            new CardSnapshot { Id = Guid.NewGuid(), Name = "daily-20261207", TotalGames = 2, TotalWins = 2, CardData = [] },
            new CardSnapshot { Id = Guid.NewGuid(), Name = "daily-20261206", TotalGames = 1, TotalWins = 1, CardData = [] },
            new PeriodicStatsResult(
                TotalGames: 1,
                TotalWins: 1,
                OverallWinRate: 1f,
                MinUseCountThreshold: 1,
                IsPercentThreshold: true,
                MinUseCountInput: "1%",
                BestWinRateCharacters: [],
                LowestWinRateCharacters: [],
                TopUseCharacters: [new CardDeltaStat(1409, "NewChar", "CardTypeCharacter", 1, 1, 1f)],
                TopUseActions: []
            ),
            new DateTime(2026, 12, 7),
            refreshedEmojis
        );
        var charField = Assert.Single(dailyEmbed.Fields!, f => f.Name == "Characters Used");
        Assert.Contains("<:1409:2> **NewChar**", charField.Value);
    }

    [Fact]
    public void BuildPendingUploadTargets_SkipsExistingAndDeduplicatesAcrossRolesAndSystemIcons()
    {
        var roles = new List<HoyolabRole>
        {
            new() { Basic = new Basic { ItemId = 1101, Name = "Existing", IconSmall = "https://img/1101.png" } },
            new() { Basic = new Basic { ItemId = 1409, Name = "NewChar", IconSmall = "https://img/1409.png" } },
            new() { Basic = new Basic { ItemId = 1409, Name = "NewCharDup", IconSmall = "https://img/1409.png" } },
            new() { Basic = new Basic { ItemId = 1410, Name = "NoIcon", IconSmall = "" } }
        };

        var existing = new HashSet<string>(StringComparer.Ordinal) { "1101", "food" };
        var targets = UpdateEmojisSlashCommand.BuildPendingUploadTargets(roles, existing);

        Assert.DoesNotContain(targets, t => t.EmojiName == "1101");
        Assert.DoesNotContain(targets, t => t.EmojiName == "food");
        Assert.DoesNotContain(targets, t => t.EmojiName == "1410");
        Assert.Single(targets, t => t.EmojiName == "1409");
        Assert.Single(targets, t => t.EmojiName == "aligned");
        Assert.Equal(HoyolabSharedUtils.FullAlignedIconUrl, targets.Single(t => t.EmojiName == "aligned").IconUrl);
    }

    [Fact]
    public async Task ExecuteWithBoundedConcurrencyAsync_NeverExceedsConcurrencyLimit()
    {
        var targets = Enumerable.Range(1, 20).ToList();
        var active = 0;
        var peak = 0;
        var gate = new object();

        var results = await UpdateEmojisSlashCommand.ExecuteWithBoundedConcurrencyAsync(
            targets,
            maxConcurrency: 4,
            async (item, ct) =>
            {
                var current = Interlocked.Increment(ref active);
                lock (gate)
                {
                    if (current > peak) peak = current;
                }

                await Task.Delay(15, ct);
                Interlocked.Decrement(ref active);
                return item * 2;
            }
        );

        Assert.Equal(20, results.Count);
        Assert.InRange(peak, 1, 4);
    }

    [Fact]
    public void FormatUpdateEmojisSummary_HandlesZeroAndLargeBatchesWithinDiscordLimit()
    {
        var empty = UpdateEmojisSlashCommand.FormatUpdateEmojisSummary([]);
        Assert.Equal("Emojis are already up to date (0 new emojis created).", empty);

        var small = UpdateEmojisSlashCommand.FormatUpdateEmojisSummary(["<:1409:111>", "<:1410:222>"]);
        Assert.Contains("Created 2 new emoji(s):", small);
        Assert.Contains("<:1409:111>", small);
        Assert.Contains("<:1410:222>", small);
        Assert.True(small.Length <= UpdateEmojisSlashCommand.DiscordMessageMaxLength);

        var largeList = Enumerable.Range(1, 120)
            .Select(i => $"<:card_{i:D3}:1234567890123456789>")
            .ToList();
        var truncated = UpdateEmojisSlashCommand.FormatUpdateEmojisSummary(largeList);
        Assert.True(truncated.Length <= UpdateEmojisSlashCommand.DiscordMessageMaxLength);
        Assert.Contains("Created 120 new emoji(s):", truncated);
        Assert.Contains("... and ", truncated);
        Assert.Contains("more.", truncated);
    }

    [Fact]
    public void BotOperatorAuthorization_AllowsOwnerAcceptedTeamMemberConfiguredOperatorAndDevRole_AndRejectsUnauthorized()
    {
        var appOperators = BotOperatorAuthorizationService.ExtractApplicationOperatorIds(
            ownerId: 100,
            teamOwnerId: 200,
            teamMembers:
            [
                (300, MembershipState.Accepted),
                (400, MembershipState.Invited)
            ]
        );

        Assert.Contains(100UL, appOperators);
        Assert.Contains(200UL, appOperators);
        Assert.Contains(300UL, appOperators);
        Assert.DoesNotContain(400UL, appOperators);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Discord:DevRoleId"] = "999",
                ["Discord:OperatorUserIds:0"] = "500"
            })
            .Build();

        var devRoleId = BotOperatorAuthorizationService.ParseDevRoleId(config);
        var configuredOps = BotOperatorAuthorizationService.ParseOperatorUserIds(config);

        // Application owner in DM (no guildRoleIds) succeeds
        Assert.Equal(PreconditionResult.Success, BotOperatorAuthorizationService.EvaluateAuthorization(100, null, devRoleId, configuredOps, appOperators));
        // Accepted team member in DM succeeds
        Assert.Equal(PreconditionResult.Success, BotOperatorAuthorizationService.EvaluateAuthorization(300, null, devRoleId, configuredOps, appOperators));
        // Configured operator user ID in DM succeeds
        Assert.Equal(PreconditionResult.Success, BotOperatorAuthorizationService.EvaluateAuthorization(500, null, devRoleId, configuredOps, appOperators));
        // Guild member with configured DevRoleId succeeds
        Assert.Equal(PreconditionResult.Success, BotOperatorAuthorizationService.EvaluateAuthorization(777, [999UL], devRoleId, configuredOps, appOperators));
        // Invited-only team member without role fails in English
        var invitedResult = BotOperatorAuthorizationService.EvaluateAuthorization(400, null, devRoleId, configuredOps, appOperators);
        Assert.IsType<PreconditionFailResult>(invitedResult);
        Assert.Contains("not authorized", ((PreconditionFailResult)invitedResult).Message, StringComparison.OrdinalIgnoreCase);
        // Unauthorized guild user without dev role fails in English
        var unauthResult = BotOperatorAuthorizationService.EvaluateAuthorization(888, [111UL], devRoleId, configuredOps, appOperators);
        Assert.IsType<PreconditionFailResult>(unauthResult);
    }

    [Fact]
    public async Task BotOperatorAuthorizationService_FallsBackGracefullyOnTransientApplicationFetchFailure()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Discord:OperatorUserIds"] = "501, 502"
            })
            .Build();

        var service = new BotOperatorAuthorizationService(
            config,
            NullLogger<BotOperatorAuthorizationService>.Instance,
            _ => throw new HttpRequestException("Discord API temporarily unavailable")
        );

        // Configured operator & default dev role still succeed even when GetCurrentApplicationAsync fails
        var opResult = await service.AuthorizeAsync(501, null);
        Assert.Equal(PreconditionResult.Success, opResult);

        var devRoleResult = await service.AuthorizeAsync(888, [BotOperatorAuthorizationService.DefaultDevRoleId]);
        Assert.Equal(PreconditionResult.Success, devRoleResult);

        var deniedResult = await service.AuthorizeAsync(999, null);
        Assert.IsType<PreconditionFailResult>(deniedResult);
    }

    [Fact]
    public void GetEmojiOrFallback_ReturnsFallbackForMissingOrNullKey()
    {
        IReadOnlyDictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["1101"] = "<:1101:123>"
        };

        Assert.Equal("<:1101:123>", map.GetEmojiOrFallback("1101"));
        Assert.Equal(":question:", map.GetEmojiOrFallback("9999"));
        Assert.Equal(":question:", map.GetEmojiOrFallback(null));
        Assert.Equal(string.Empty, map.GetEmojiOrFallback("9999", string.Empty));
    }
}
