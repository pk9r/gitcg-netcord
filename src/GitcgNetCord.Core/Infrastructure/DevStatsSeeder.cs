using GitcgNetCord.Core.Entities;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Mock;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetCord;
using NetCord.Rest;
using SharedUtils;

namespace GitcgNetCord.Core.Infrastructure;

public sealed record DevSeedResult(
    ulong DiscordUserId,
    string GameRoleId,
    int GameVersionsCount,
    int CardSnapshotsCount,
    int TrackedMatchesCount
);

public class DevStatsSeeder
{
    public const ulong OfflineFallbackDiscordUserId = 100000000000000001UL;

    private static readonly (string VersionNumber, string Name, int DaysAgo)[] SeedVersions =
    [
        ("5.5", "Day of the Flame's Return", 45),
        ("5.6", "Paralogism", 25),
        ("5.7", "A Space and Time for You", 15)
    ];

    private static readonly string[] MatchTypes =
    [
        "Matching Mode",
        "Arena of Champions",
        "Teammate Invitation"
    ];

    private static readonly string[] Opponents =
    [
        "CynoMain",
        "KazuhaEnjoyer",
        "MonaMaster",
        "VentiTactician",
        "AlhaithamPro"
    ];

    private static readonly int[][] SelfLineups =
    [
        [1211, 1303, 1703],
        [1401, 1503, 1105],
        [1211, 1703, 1401]
    ];

    private static readonly int[][] OppositeLineups =
    [
        [1105, 1401, 1503],
        [1303, 1503, 1703],
        [1211, 1105, 1303]
    ];

    private readonly AppDbContext _dbContext;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly IConfiguration _configuration;
    private readonly IOptions<HoyolabMockOptions> _mockOptions;
    private readonly ILogger<DevStatsSeeder> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly Func<string, CancellationToken, Task<ulong?>> _resolveApplicationOwnerAsync;

    public DevStatsSeeder(
        AppDbContext dbContext,
        IHostEnvironment hostEnvironment,
        IConfiguration configuration,
        IOptions<HoyolabMockOptions> mockOptions,
        ILogger<DevStatsSeeder> logger,
        TimeProvider? timeProvider = null)
        : this(
            dbContext,
            hostEnvironment,
            configuration,
            mockOptions,
            logger,
            timeProvider,
            ResolveApplicationOwnerViaDiscordRestAsync)
    {
    }

    internal DevStatsSeeder(
        AppDbContext dbContext,
        IHostEnvironment hostEnvironment,
        IConfiguration configuration,
        IOptions<HoyolabMockOptions> mockOptions,
        ILogger<DevStatsSeeder> logger,
        TimeProvider? timeProvider,
        Func<string, CancellationToken, Task<ulong?>> resolveApplicationOwnerAsync)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _hostEnvironment = hostEnvironment ?? throw new ArgumentNullException(nameof(hostEnvironment));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _mockOptions = mockOptions ?? throw new ArgumentNullException(nameof(mockOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _resolveApplicationOwnerAsync = resolveApplicationOwnerAsync ?? throw new ArgumentNullException(nameof(resolveApplicationOwnerAsync));
    }

    public async Task<DevSeedResult> SeedAsync(
        ulong? explicitDiscordUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (_hostEnvironment.IsProduction())
        {
            throw new InvalidOperationException(
                "DevStatsSeeder is strictly disabled in Production environments."
            );
        }

        var targetDiscordUserId = await ResolveTargetDiscordUserIdAsync(explicitDiscordUserId, cancellationToken);
        var mock = _mockOptions.Value;
        var nowUtc = _timeProvider.GetUtcNow();

        await UpsertUserAndMockAccountAsync(targetDiscordUserId, mock, cancellationToken);
        await UpsertGameVersionsAsync(nowUtc, cancellationToken);
        var snapshotCount = await UpsertCardSnapshotsAsync(targetDiscordUserId, mock, nowUtc, cancellationToken);
        var matchCount = await UpsertTrackedMatchesAsync(mock, nowUtc, cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Seeded non-Production dataset for DiscordUserId={DiscordUserId}, GameUid={GameRoleId}: {Versions} version(s), {Snapshots} snapshot(s), {Matches} tracked match(es).",
            targetDiscordUserId,
            mock.MockGameRoleId,
            SeedVersions.Length,
            snapshotCount,
            matchCount
        );

        return new DevSeedResult(
            DiscordUserId: targetDiscordUserId,
            GameRoleId: mock.MockGameRoleId,
            GameVersionsCount: SeedVersions.Length,
            CardSnapshotsCount: snapshotCount,
            TrackedMatchesCount: matchCount
        );
    }

    public async Task<ulong> ResolveTargetDiscordUserIdAsync(
        ulong? explicitDiscordUserId,
        CancellationToken cancellationToken = default)
    {
        if (explicitDiscordUserId is > 0)
        {
            return explicitDiscordUserId.Value;
        }

        var configuredRaw = _configuration["DevSeed:DiscordUserId"]
            ?? _configuration["DEV_SEED_DISCORD_USER_ID"];
        if (ulong.TryParse(configuredRaw?.Trim(), out var configuredId) && configuredId > 0)
        {
            return configuredId;
        }

        var token = _configuration["Discord:Token"] ?? _configuration["Token"];
        if (!string.IsNullOrWhiteSpace(token))
        {
            var ownerId = await _resolveApplicationOwnerAsync(token, cancellationToken);
            if (ownerId is > 0)
            {
                return ownerId.Value;
            }

            if (!_hostEnvironment.IsDevelopment())
            {
                throw new InvalidOperationException(
                    "Unable to determine Discord application owner ID from Discord REST API, and no explicit Discord user ID was provided."
                );
            }

            _logger.LogWarning(
                "Could not resolve Discord application owner ID; falling back to offline Development placeholder user ID {FallbackUserId}.",
                OfflineFallbackDiscordUserId
            );
            return OfflineFallbackDiscordUserId;
        }

        if (_hostEnvironment.IsDevelopment())
        {
            _logger.LogInformation(
                "No Discord:Token or explicit Discord user ID configured; binding Development seed data to deterministic offline fallback user ID {FallbackUserId}.",
                OfflineFallbackDiscordUserId
            );
            return OfflineFallbackDiscordUserId;
        }

        throw new InvalidOperationException(
            $"Target Discord user ID could not be resolved in '{_hostEnvironment.EnvironmentName}': configure '--discord-user-id', 'DevSeed:DiscordUserId', or 'Discord:Token'."
        );
    }

    private static async Task<ulong?> ResolveApplicationOwnerViaDiscordRestAsync(
        string token,
        CancellationToken cancellationToken)
    {
        using var restClient = new RestClient(new BotToken(token));
        var application = await restClient.GetCurrentApplicationAsync(cancellationToken: cancellationToken);
        return application.Team?.OwnerId ?? application.Owner?.Id;
    }

    private async Task UpsertUserAndMockAccountAsync(
        ulong discordUserId,
        HoyolabMockOptions mock,
        CancellationToken cancellationToken)
    {
        var user = await _dbContext.DiscordUsers
            .FirstOrDefaultAsync(x => x.Id == discordUserId, cancellationToken);

        if (user is null)
        {
            user = new DiscordUser { Id = discordUserId };
            _dbContext.DiscordUsers.Add(user);
        }

        var account = await _dbContext.HoyolabAccounts
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x => x.DiscordUserId == discordUserId && x.GameRoleId == mock.MockGameRoleId,
                cancellationToken
            );

        if (account is null)
        {
            account = new HoyolabAccount
            {
                Id = Guid.NewGuid(),
                DiscordUserId = discordUserId,
                HoyolabUserId = mock.MockHoyolabUserId,
                Token = mock.MockToken,
                GameRoleId = mock.MockGameRoleId,
                Region = mock.MockRegion,
                IsDailySnapshotEnabled = true,
                IsMatchTrackingEnabled = true,
                IsDeleted = false
            };
            _dbContext.HoyolabAccounts.Add(account);
        }
        else
        {
            account.HoyolabUserId = mock.MockHoyolabUserId;
            account.Token = mock.MockToken;
            account.Region = mock.MockRegion;
            account.IsDailySnapshotEnabled = true;
            account.IsMatchTrackingEnabled = true;
            account.IsDeleted = false;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var active = await _dbContext.ActiveHoyolabAccounts
            .FirstOrDefaultAsync(x => x.DiscordUserId == discordUserId, cancellationToken);

        if (active is null)
        {
            _dbContext.ActiveHoyolabAccounts.Add(new ActiveHoyolabAccount
            {
                DiscordUserId = discordUserId,
                HoyolabAccountId = account.Id
            });
        }
        else
        {
            active.HoyolabAccountId ??= account.Id;
        }
    }

    private async Task UpsertGameVersionsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        foreach (var (versionNumber, name, daysAgo) in SeedVersions)
        {
            var releaseDate = nowUtc.AddDays(-daysAgo);
            var existing = await _dbContext.GameVersions
                .FirstOrDefaultAsync(x => x.VersionNumber == versionNumber, cancellationToken);

            if (existing is null)
            {
                _dbContext.GameVersions.Add(new GameVersion
                {
                    VersionNumber = versionNumber,
                    Name = name,
                    ReleaseDate = releaseDate,
                    IsProcessed = true
                });
            }
            else
            {
                existing.Name = name;
                existing.ReleaseDate = releaseDate;
                existing.IsProcessed = true;
            }
        }
    }

    private async Task<int> UpsertCardSnapshotsAsync(
        ulong discordUserId,
        HoyolabMockOptions mock,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var count = 0;

        // 1. Version snapshots matching SeedVersions
        double[] versionFactors = [0.15, 0.25, 0.35];
        for (var i = 0; i < SeedVersions.Length; i++)
        {
            var (versionNumber, _, daysAgo) = SeedVersions[i];
            await UpsertSingleSnapshotAsync(
                gameUid: mock.MockGameRoleId,
                region: mock.MockRegion,
                discordUserId: null,
                name: versionNumber,
                type: SnapshotType.GameVersion,
                createdAt: nowUtc.AddDays(-daysAgo),
                cardData: BuildScaledCardData(versionFactors[i]),
                cancellationToken: cancellationToken
            );
            count++;
        }

        // 2. 14 days of daily snapshots (ending yesterday so today's live delta stays > 0)
        var offset = ServerTimeUtils.GetServerUtcOffset(mock.MockRegion);
        for (var dayIndex = 0; dayIndex < 14; dayIndex++)
        {
            var daysBack = 14 - dayIndex;
            var snapshotUtc = nowUtc.AddDays(-daysBack);
            var localGameDate = (snapshotUtc.ToOffset(offset) - TimeSpan.FromHours(4)).Date;
            var dailyName = $"daily-{localGameDate:yyyyMMdd}";
            var factor = 0.40 + (dayIndex * 0.032); // 0.40 .. 0.816 (< 1.0)

            await UpsertSingleSnapshotAsync(
                gameUid: mock.MockGameRoleId,
                region: mock.MockRegion,
                discordUserId: null,
                name: dailyName,
                type: SnapshotType.Daily,
                createdAt: snapshotUtc,
                cardData: BuildScaledCardData(factor),
                cancellationToken: cancellationToken
            );
            count++;
        }

        // 3. UserCustom baseline snapshot
        await UpsertSingleSnapshotAsync(
            gameUid: mock.MockGameRoleId,
            region: mock.MockRegion,
            discordUserId: discordUserId,
            name: "season-start",
            type: SnapshotType.UserCustom,
            createdAt: nowUtc.AddDays(-10),
            cardData: BuildScaledCardData(0.50),
            cancellationToken: cancellationToken
        );
        count++;

        return count;
    }

    private async Task UpsertSingleSnapshotAsync(
        string gameUid,
        string region,
        ulong? discordUserId,
        string name,
        SnapshotType type,
        DateTimeOffset createdAt,
        Dictionary<int, CardStatSummary> cardData,
        CancellationToken cancellationToken)
    {
        var (totalGames, totalWins) = ComputeCharacterTotals(cardData);
        var normalizedName = name.ToLowerInvariant();

        CardSnapshot? existing;
        if (type == SnapshotType.UserCustom)
        {
            existing = await _dbContext.CardSnapshots.FirstOrDefaultAsync(
                x => x.GameUid == gameUid &&
                     x.SnapshotType == SnapshotType.UserCustom &&
                     x.DiscordUserId == discordUserId &&
                     x.Name.ToLower() == normalizedName,
                cancellationToken
            );
        }
        else
        {
            existing = await _dbContext.CardSnapshots.FirstOrDefaultAsync(
                x => x.GameUid == gameUid &&
                     x.SnapshotType != SnapshotType.UserCustom &&
                     x.Name.ToLower() == normalizedName,
                cancellationToken
            );
        }

        if (existing is null)
        {
            _dbContext.CardSnapshots.Add(new CardSnapshot
            {
                Id = Guid.NewGuid(),
                GameUid = gameUid,
                Region = region,
                DiscordUserId = type == SnapshotType.UserCustom ? discordUserId : null,
                Name = name,
                SnapshotType = type,
                CreatedAt = createdAt,
                TotalGames = totalGames,
                TotalWins = totalWins,
                CardData = cardData
            });
        }
        else
        {
            existing.Name = name;
            existing.Region = region;
            existing.DiscordUserId = type == SnapshotType.UserCustom ? discordUserId : null;
            existing.SnapshotType = type;
            existing.CreatedAt = createdAt;
            existing.TotalGames = totalGames;
            existing.TotalWins = totalWins;
            existing.CardData = cardData;
        }
    }

    private async Task<int> UpsertTrackedMatchesAsync(
        HoyolabMockOptions mock,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        const int totalMatches = 30;
        var baseTime = nowUtc.AddDays(-14);

        for (var i = 0; i < totalMatches; i++)
        {
            var gameId = $"seed-match-{i + 1:000}";
            var matchTimeUtc = baseTime.AddHours(i * 10 + 1);
            var matchType = MatchTypes[i % MatchTypes.Length];
            var opponent = Opponents[i % Opponents.Length];
            var isWin = i % 3 != 2;
            var selfLineup = SelfLineups[i % SelfLineups.Length].ToList();
            var oppLineup = OppositeLineups[i % OppositeLineups.Length].ToList();

            var existing = await _dbContext.TrackedMatches
                .FirstOrDefaultAsync(
                    x => x.GameUid == mock.MockGameRoleId && x.GameId == gameId,
                    cancellationToken
                );

            if (existing is null)
            {
                _dbContext.TrackedMatches.Add(new TrackedMatch
                {
                    Id = Guid.NewGuid(),
                    GameUid = mock.MockGameRoleId,
                    Region = mock.MockRegion,
                    GameId = gameId,
                    MatchType = matchType,
                    MatchTimeUtc = matchTimeUtc,
                    IsWin = isWin,
                    SelfName = mock.MockNickname,
                    OppositeName = opponent,
                    SelfLineupCardIds = selfLineup,
                    OppositeLineupCardIds = oppLineup,
                    IsWhitelistedMode = true,
                    IsStatsIncluded = true,
                    CreatedAt = matchTimeUtc
                });
            }
            else
            {
                existing.Region = mock.MockRegion;
                existing.MatchType = matchType;
                existing.MatchTimeUtc = matchTimeUtc;
                existing.IsWin = isWin;
                existing.SelfName = mock.MockNickname;
                existing.OppositeName = opponent;
                existing.SelfLineupCardIds = selfLineup;
                existing.OppositeLineupCardIds = oppLineup;
                existing.IsWhitelistedMode = true;
                existing.IsStatsIncluded = true;
            }
        }

        return totalMatches;
    }

    internal static Dictionary<int, CardStatSummary> BuildScaledCardData(double factor)
    {
        var dict = new Dictionary<int, CardStatSummary>(HoyolabMockDatasetBuilder.BaselineCards.Count);
        foreach (var card in HoyolabMockDatasetBuilder.BaselineCards)
        {
            var maxUse = Math.Max(0, card.LiveUseCount - 1);
            var useCount = Math.Clamp((int)Math.Floor(card.LiveUseCount * factor), 1, maxUse);

            var proficiency = 0;
            if (card.LiveProficiency > 0)
            {
                var maxProf = Math.Max(0, card.LiveProficiency - 1);
                proficiency = Math.Clamp((int)Math.Floor(card.LiveProficiency * factor), 0, Math.Min(useCount, maxProf));
            }

            dict[card.Id] = new CardStatSummary(useCount, proficiency);
        }

        return dict;
    }

    private static (int TotalGames, int TotalWins) ComputeCharacterTotals(
        IReadOnlyDictionary<int, CardStatSummary> cardData)
    {
        var charUseSum = 0;
        var charWinSum = 0;

        foreach (var card in HoyolabMockDatasetBuilder.BaselineCards)
        {
            if (card.CardType != "CardTypeCharacter")
            {
                continue;
            }

            if (cardData.TryGetValue(card.Id, out var summary))
            {
                charUseSum += summary.UseCount;
                charWinSum += summary.Proficiency;
            }
        }

        return (charUseSum / 3, charWinSum / 3);
    }
}
