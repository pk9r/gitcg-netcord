using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Infrastructure;
using HoyolabHttpClient.Configuration;
using Microsoft.EntityFrameworkCore;
using NetCord.Rest;

namespace GitcgNetCord.MainApp.Infrastructure;

/// <summary>
/// Idempotent non-production seeder populating baseline accounts, game versions, card snapshots, and tracked matches.
/// </summary>
public sealed class DevStatsSeeder(
    AppDbContext dbContext,
    TimeProvider? timeProvider = null
)
{
    public const ulong OfflineDevelopmentPlaceholderDiscordUserId = 100000000000000001UL;

    public sealed record SeedResult(
        ulong DiscordUserId,
        string GameUid,
        int GameVersionsAdded,
        int CardSnapshotsAdded,
        int TrackedMatchesAdded
    );

    public async Task<SeedResult> SeedAsync(
        ulong discordUserId,
        HoyolabMockOptions? mockOptions = null,
        CancellationToken cancellationToken = default
    )
    {
        var options = mockOptions ?? new HoyolabMockOptions();
        var nowUtc = (timeProvider ?? TimeProvider.System).GetUtcNow();
        var todayUtc = new DateTimeOffset(nowUtc.UtcDateTime.Date, TimeSpan.Zero);

        var user = await dbContext.DiscordUsers
            .Include(x => x.ActiveHoyolabAccount)
            .FirstOrDefaultAsync(x => x.Id == discordUserId, cancellationToken);

        if (user is null)
        {
            user = new DiscordUser { Id = discordUserId };
            dbContext.DiscordUsers.Add(user);
        }

        var mockToken = $"{options.MockTokenPrefix}dev-seed-token";
        var account = await dbContext.HoyolabAccounts
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x => x.DiscordUserId == discordUserId && x.GameRoleId == options.MockGameRoleId,
                cancellationToken
            );

        if (account is null)
        {
            account = new HoyolabAccount
            {
                Id = Guid.NewGuid(),
                DiscordUserId = discordUserId,
                HoyolabUserId = options.MockHoyolabUserId,
                Token = mockToken,
                GameRoleId = options.MockGameRoleId,
                Region = options.MockRegion,
                IsDailySnapshotEnabled = true,
                IsMatchTrackingEnabled = true,
                LastDailyCheckDate = DateOnly.FromDateTime(todayUtc.UtcDateTime),
                IsDeleted = false
            };
            dbContext.HoyolabAccounts.Add(account);
        }
        else
        {
            account.HoyolabUserId = options.MockHoyolabUserId;
            account.Token = mockToken;
            account.Region = options.MockRegion;
            account.IsDailySnapshotEnabled = true;
            account.IsMatchTrackingEnabled = true;
            account.IsDeleted = false;
        }

        var activeAccount = await dbContext.ActiveHoyolabAccounts
            .FirstOrDefaultAsync(x => x.DiscordUserId == discordUserId, cancellationToken);

        if (activeAccount is null)
        {
            dbContext.ActiveHoyolabAccounts.Add(new ActiveHoyolabAccount
            {
                DiscordUserId = discordUserId,
                HoyolabAccountId = account.Id
            });
        }
        else if (activeAccount.HoyolabAccountId is null)
        {
            activeAccount.HoyolabAccountId = account.Id;
        }

        var versionSpecs = new (string VersionNumber, string Name, int DaysAgo)[]
        {
            ("5.4", "Version 5.4", 84),
            ("5.5", "Version 5.5", 42),
            ("5.6", "Version 5.6", 14)
        };

        var existingVersions = await dbContext.GameVersions
            .Select(x => x.VersionNumber)
            .ToHashSetAsync(StringComparer.Ordinal, cancellationToken);

        var versionsAdded = 0;
        foreach (var (versionNumber, name, daysAgo) in versionSpecs)
        {
            if (existingVersions.Contains(versionNumber))
            {
                continue;
            }

            dbContext.GameVersions.Add(new GameVersion
            {
                VersionNumber = versionNumber,
                Name = name,
                ReleaseDate = todayUtc.AddDays(-daysAgo),
                IsProcessed = true
            });
            versionsAdded++;
        }

        var existingSnapshotNames = await dbContext.CardSnapshots
            .Where(x => x.GameUid == options.MockGameRoleId)
            .Select(x => x.Name)
            .ToHashSetAsync(StringComparer.Ordinal, cancellationToken);

        var snapshotsAdded = 0;
        var versionSnapshotName = "5.6";
        if (!existingSnapshotNames.Contains(versionSnapshotName))
        {
            dbContext.CardSnapshots.Add(CreateSnapshot(
                options,
                discordUserId,
                versionSnapshotName,
                SnapshotType.GameVersion,
                todayUtc.AddDays(-14),
                dayIndex: 0
            ));
            snapshotsAdded++;
        }

        for (var i = 13; i >= 1; i--)
        {
            var date = todayUtc.AddDays(-i);
            var dailyName = $"daily-{date:yyyyMMdd}";
            if (existingSnapshotNames.Contains(dailyName))
            {
                continue;
            }

            dbContext.CardSnapshots.Add(CreateSnapshot(
                options,
                discordUserId,
                dailyName,
                SnapshotType.Daily,
                date.AddHours(4),
                dayIndex: 14 - i
            ));
            snapshotsAdded++;
        }

        const string customSnapshotName = "custom-e2e-baseline";
        if (!existingSnapshotNames.Contains(customSnapshotName))
        {
            dbContext.CardSnapshots.Add(CreateSnapshot(
                options,
                discordUserId,
                customSnapshotName,
                SnapshotType.UserCustom,
                todayUtc.AddDays(-7).AddHours(12),
                dayIndex: 7
            ));
            snapshotsAdded++;
        }

        var existingMatchIds = await dbContext.TrackedMatches
            .Where(x => x.GameUid == options.MockGameRoleId)
            .Select(x => x.GameId)
            .ToHashSetAsync(StringComparer.Ordinal, cancellationToken);

        var matchesAdded = 0;
        var matchTypes = new[] { "Matching Mode", "Arena of Champions", "Teammate Invitation" };
        for (var i = 1; i <= 30; i++)
        {
            var gameId = $"mock-match-{i:D2}";
            if (existingMatchIds.Contains(gameId))
            {
                continue;
            }

            dbContext.TrackedMatches.Add(new TrackedMatch
            {
                Id = Guid.NewGuid(),
                GameUid = options.MockGameRoleId,
                Region = options.MockRegion,
                GameId = gameId,
                MatchType = matchTypes[(i - 1) % matchTypes.Length],
                MatchTimeUtc = nowUtc.AddHours(-(31 - i) * 3),
                IsWin = i % 3 != 0,
                SelfName = options.MockNickname,
                OppositeName = $"Opponent-{i:D2}",
                SelfLineupCardIds = [1101, 1201, 1303],
                OppositeLineupCardIds = [1102, 1202, 1304],
                IsWhitelistedMode = true,
                IsStatsIncluded = true,
                CreatedAt = nowUtc
            });
            matchesAdded++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new SeedResult(
            discordUserId,
            options.MockGameRoleId,
            versionsAdded,
            snapshotsAdded,
            matchesAdded
        );
    }

    public static async Task<ulong> ResolveTargetDiscordUserIdAsync(
        string[] args,
        IConfiguration configuration,
        IHostEnvironment environment,
        CancellationToken cancellationToken = default
    )
    {
        var cliUserId = TryGetCliDiscordUserId(args);
        if (!string.IsNullOrWhiteSpace(cliUserId))
        {
            if (ulong.TryParse(cliUserId, out var parsedCliId) && parsedCliId > 0)
            {
                return parsedCliId;
            }

            throw new InvalidOperationException($"Invalid --discord-user-id value '{cliUserId}'.");
        }

        var configUserId = configuration["DevSeed:DiscordUserId"];
        if (!string.IsNullOrWhiteSpace(configUserId))
        {
            if (ulong.TryParse(configUserId, out var parsedConfigId) && parsedConfigId > 0)
            {
                return parsedConfigId;
            }

            throw new InvalidOperationException($"Invalid DevSeed:DiscordUserId value '{configUserId}'.");
        }

        var token = configuration["Discord:Token"] ?? configuration["Token"];
        if (!string.IsNullOrWhiteSpace(token))
        {
            try
            {
                using var restClient = new RestClient(new NetCord.BotToken(token));
                var app = await restClient.GetCurrentApplicationAsync(cancellationToken: cancellationToken);
                if (app.Owner is not null && app.Owner.Id > 0)
                {
                    return app.Owner.Id;
                }
            }
            catch when (environment.IsDevelopment())
            {
                // Fall back to deterministic placeholder in offline Development when Discord REST is unreachable.
            }
        }

        if (environment.IsDevelopment())
        {
            return OfflineDevelopmentPlaceholderDiscordUserId;
        }

        throw new InvalidOperationException(
            "Unable to resolve target Discord user ID for seeding outside Development. Pass --discord-user-id <id> or set DevSeed:DiscordUserId."
        );
    }

    public static string? TryGetCliDiscordUserId(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("--discord-user-id", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return args[i + 1];
            }

            const string prefix = "--discord-user-id=";
            if (args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return args[i][prefix.Length..];
            }
        }

        return null;
    }

    private static CardSnapshot CreateSnapshot(
        HoyolabMockOptions options,
        ulong discordUserId,
        string name,
        SnapshotType snapshotType,
        DateTimeOffset createdAt,
        int dayIndex
    )
    {
        var totalGames = 20 + dayIndex * 3;
        var totalWins = 12 + dayIndex * 2;
        return new CardSnapshot
        {
            Id = Guid.NewGuid(),
            GameUid = options.MockGameRoleId,
            Region = options.MockRegion,
            DiscordUserId = discordUserId,
            Name = name,
            SnapshotType = snapshotType,
            CreatedAt = createdAt,
            TotalGames = totalGames,
            TotalWins = totalWins,
            CardData = new Dictionary<int, CardStatSummary>
            {
                [1101] = new(UseCount: 15 + dayIndex * 2, Proficiency: 10 + dayIndex),
                [1201] = new(UseCount: 12 + dayIndex * 2, Proficiency: 8 + dayIndex),
                [1303] = new(UseCount: 10 + dayIndex, Proficiency: 7 + dayIndex),
                [311101] = new(UseCount: 14 + dayIndex * 2, Proficiency: 0),
                [332001] = new(UseCount: 18 + dayIndex * 2, Proficiency: 0)
            }
        };
    }
}
