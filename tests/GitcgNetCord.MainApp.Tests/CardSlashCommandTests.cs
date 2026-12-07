using System.Globalization;
using GitcgNetCord.MainApp.Commands.Slash;
using GitcgNetCord.Core.Entities;
using GitcgNetCord.Core.Entities.Repositories;
using GitcgNetCord.MainApp.Entities.Repositories;
using GitcgNetCord.Core.Enums;
using GitcgNetCord.MainApp.Enums;
using GitcgNetCord.Core.Models;
using GitcgNetCord.MainApp.Models;
using HoyolabHttpClient.Models;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class CardSlashCommandTests
{
    private static Card CreateCard(
        int id,
        string name,
        string cardType,
        string icon,
        string image,
        string largeIcon = "",
        int useCount = 0,
        int proficiency = 0
    )
    {
        return new Card
        {
            Id = id,
            Name = name,
            CardType = cardType,
            Icon = icon,
            Image = image,
            LargeIcon = largeIcon,
            UseCount = useCount,
            Proficiency = proficiency,
            Desc = "",
            Tags = [],
            CardSkills = [],
            ActionCost = [],
            CardSources = [],
            DeckRecommend = "",
            CardWiki = "",
            Category = ""
        };
    }

    [Theory]
    [InlineData("")]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    [InlineData("vi-VN")]
    public void FormatWinRate_AcrossCultures_FormatsTwoDecimalsWithoutSpace(string cultureName)
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = string.IsNullOrEmpty(cultureName)
                ? CultureInfo.InvariantCulture
                : CultureInfo.GetCultureInfo(cultureName);

            Assert.Equal("75.00%", CardSlashCommand.FormatWinRate(0.75f));
            Assert.Equal("0.00%", CardSlashCommand.FormatWinRate(0f));
            Assert.Equal("100.00%", CardSlashCommand.FormatWinRate(1f));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Theory]
    [InlineData(CardStatsOutputFormat.ImageDashboard, 0, 0, 1, 1)]
    [InlineData(CardStatsOutputFormat.ImageDashboard, 50, 99, 15, 20)]
    [InlineData(CardStatsOutputFormat.ImageCharts, -3, 12, 1, 12)]
    [InlineData(CardStatsOutputFormat.Embed, 0, 99, 0, 99)]
    public void ResolveEffectiveCounts_ClampsImageModesAndPreservesEmbed(
        CardStatsOutputFormat format,
        int inputWinRate,
        int inputUse,
        int expectedWinRate,
        int expectedUse
    )
    {
        var (actualWinRate, actualUse) = CardSlashCommand.ResolveEffectiveCounts(format, inputWinRate, inputUse);

        Assert.Equal(expectedWinRate, actualWinRate);
        Assert.Equal(expectedUse, actualUse);
    }

    [Fact]
    public void BuildRenderData_PrefersLargeIconForCharactersAndImageForActions()
    {
        var cards = new List<Card>
        {
            CreateCard(1101, "Furina", "CardTypeCharacter", "https://cdn/furina_icon.png", "https://cdn/furina_card.png", largeIcon: "https://cdn/furina_large.png"),
            CreateCard(1102, "Nahida", "CardTypeCharacter", "https://cdn/nahida_icon.png", "https://cdn/nahida_card.png", largeIcon: ""),
            CreateCard(311001, "Changing Shifts", "CardTypeEvent", "https://cdn/action_icon.png", "https://cdn/action_card.png", largeIcon: "https://cdn/action_large.png"),
            CreateCard(311002, "Leave it to Me!", "CardTypeEvent", "https://cdn/action2_icon.png", "", largeIcon: "https://cdn/action2_large.png")
        };

        var furinaStat = new CardDeltaStat(1101, "Furina", "CardTypeCharacter", 10, 7, 0.7f);
        var nahidaStat = new CardDeltaStat(1102, "Nahida", "CardTypeCharacter", 8, 5, 0.625f);
        var action1Stat = new CardDeltaStat(311001, "Changing Shifts", "CardTypeEvent", 22, 0, 0f);
        var action2Stat = new CardDeltaStat(311002, "Leave it to Me!", "CardTypeEvent", 15, 0, 0f);

        var result = new PeriodicStatsResult(
            TotalGames: 10,
            TotalWins: 7,
            OverallWinRate: 0.7f,
            MinUseCountThreshold: 1,
            IsPercentThreshold: true,
            MinUseCountInput: "1%",
            BestWinRateCharacters: [furinaStat, nahidaStat],
            LowestWinRateCharacters: [nahidaStat, furinaStat],
            TopUseCharacters: [furinaStat, nahidaStat],
            TopUseActions: [action1Stat, action2Stat],
            UsedCharacters: [furinaStat, nahidaStat]
        );

        var avatarMap = new Dictionary<int, string>
        {
            [1101] = "https://cdn/furina_icon_small.png"
        };

        var renderData = CardSlashCommand.BuildRenderData("Traveler", "800000001", "All-time", result, cards, [], avatarMap);

        Assert.Equal("https://cdn/furina_icon_small.png", renderData.BestWinRateCharacters[0].IconUrl);
        Assert.Equal("https://cdn/nahida_icon.png", renderData.BestWinRateCharacters[1].IconUrl);
        Assert.Equal("https://cdn/action_card.png", renderData.TopUseActions[0].IconUrl);
        Assert.Equal("https://cdn/action2_large.png", renderData.TopUseActions[1].IconUrl);
        Assert.Equal(2, renderData.UsedCharacters.Count);

        // Without role avatar override, character falls back to LargeIcon
        var fallbackData = CardSlashCommand.BuildRenderData("Traveler", "800000001", "All-time", result, cards, []);
        Assert.Equal("https://cdn/furina_large.png", fallbackData.BestWinRateCharacters[0].IconUrl);
    }

    [Fact]
    public void BuildSnapshotTrendSeries_MultipleIntervals_ComputesPerIntervalWinRates()
    {
        var t0 = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var startSnapshot = new CardSnapshot
        {
            Name = "5.6",
            CreatedAt = t0,
            TotalGames = 100,
            TotalWins = 60
        };

        var snapshots = new List<CardSnapshotSummaryItem>
        {
            new("5.6", SnapshotType.GameVersion, t0, 100, 60),
            new("daily-20261202", SnapshotType.Daily, t0.AddDays(1), 120, 75),
            new("daily-20261203", SnapshotType.Daily, t0.AddDays(2), 140, 84)
        };

        var (points, isInterval) = CardSlashCommand.BuildSnapshotTrendSeries(
            snapshots,
            startSnapshot,
            endSnapshot: null,
            liveTotalGames: 150,
            liveTotalWins: 92,
            now: t0.AddDays(3)
        );

        Assert.True(isInterval);
        Assert.Equal(3, points.Count);

        Assert.Equal("12-02", points[0].Label);
        Assert.Equal(20, points[0].TotalGames);
        Assert.Equal(15, points[0].TotalWins);
        Assert.Equal(0.75f, points[0].WinRate, precision: 4);

        Assert.Equal("12-03", points[1].Label);
        Assert.Equal(20, points[1].TotalGames);
        Assert.Equal(9, points[1].TotalWins);
        Assert.Equal(0.45f, points[1].WinRate, precision: 4);

        Assert.Equal("Present", points[2].Label);
        Assert.Equal(10, points[2].TotalGames);
        Assert.Equal(8, points[2].TotalWins);
        Assert.Equal(0.80f, points[2].WinRate, precision: 4);
    }

    [Fact]
    public void BuildSnapshotTrendSeries_SingleInterval_FallsBackToCumulativePoints()
    {
        var t0 = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var snapshots = new List<CardSnapshotSummaryItem>
        {
            new("daily-20261201", SnapshotType.Daily, t0, 50, 30),
            new("daily-20261202", SnapshotType.Daily, t0.AddDays(1), 65, 42)
        };

        var (points, isInterval) = CardSlashCommand.BuildSnapshotTrendSeries(
            snapshots,
            startSnapshot: null,
            endSnapshot: null,
            liveTotalGames: 65,
            liveTotalWins: 42,
            now: t0.AddDays(2)
        );

        Assert.False(isInterval);
        Assert.Equal(2, points.Count);
        Assert.Equal(50, points[0].TotalGames);
        Assert.Equal(65, points[1].TotalGames);
    }

    [Fact]
    public void BuildSnapshotTrendPoints_BoundedEndSnapshot_DoesNotAppendPresent()
    {
        var t0 = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var endSnapshot = new CardSnapshot { Name = "5.7", CreatedAt = t0.AddDays(2), TotalGames = 40, TotalWins = 24 };
        var snapshots = new List<CardSnapshotSummaryItem>
        {
            new("daily-20261201", SnapshotType.Daily, t0, 10, 6),
            new("5.7", SnapshotType.GameVersion, t0.AddDays(2), 40, 24)
        };

        var points = CardSlashCommand.BuildSnapshotTrendPoints(
            snapshots,
            startSnapshot: null,
            endSnapshot: endSnapshot,
            liveTotalGames: 80,
            liveTotalWins: 50,
            now: t0.AddDays(5)
        );

        Assert.Equal(2, points.Count);
        Assert.DoesNotContain(points, p => p.Label == "Present");
    }
}
