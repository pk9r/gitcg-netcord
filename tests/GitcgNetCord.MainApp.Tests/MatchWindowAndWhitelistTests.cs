using GitcgNetCord.Core.Configuration;
using GitcgNetCord.MainApp.Configuration;
using GitcgNetCord.Core.Infrastructure;
using GitcgNetCord.MainApp.Infrastructure;
using HoyolabHttpClient.Responses.GcgBasicInfo;
using Microsoft.Extensions.Options;
using Xunit;

namespace GitcgNetCord.MainApp.Tests;

public class MatchWindowAndWhitelistTests
{
    private static Replay CreateReplay(
        string gameId,
        string matchType,
        string opponent,
        int hour,
        int minute,
        bool isWin = true
    ) => new()
    {
        GameId = gameId,
        MatchType = matchType,
        IsWin = isWin,
        MatchTime = new MatchTime
        {
            Year = 2026,
            Month = 12,
            Day = 6,
            Hour = hour,
            Minute = minute,
            Second = 0
        },
        Self = new PlayerInfo
        {
            Name = "@Meow-Meow",
            Linups = ["https://img/1.png", "https://img/2.png", "https://img/3.png"]
        },
        Opposite = new PlayerInfo
        {
            Name = opponent,
            Linups = ["https://img/4.png", "https://img/5.png", "https://img/6.png"]
        }
    };

    [Fact]
    public void DetectNewMatches_ReusedGameId_DetectsOnlyNewMatchInChronologicalOrder()
    {
        var detector = new MatchWindowDetector();
        var m1 = CreateReplay("10", "Arena of Champions", "Opp1", 20, 10);
        var m2 = CreateReplay("10", "Arena of Champions", "Opp2", 20, 20);
        var m3 = CreateReplay("10", "Arena of Champions", "Opp3", 20, 30);
        var m4 = CreateReplay("10", "Matching Mode", "Opp4", 20, 40);

        // API returns newest-first: [m3, m2, m1]
        var baseline = detector.BuildBaselineWindow([m3, m2, m1]);

        // Next poll returns newest-first: [m4, m3, m2]
        var result = detector.DetectNewMatches(baseline, [m4, m3, m2]);

        Assert.Single(result.NewMatchesOldestFirst);
        Assert.Equal("Opp4", result.NewMatchesOldestFirst[0].Opposite.Name);
        Assert.Equal(3, result.UpdatedWindowOldestFirst.Count);
    }

    [Fact]
    public void DetectNewMatches_ConsecutiveIdenticalSameMinuteMatches_DetectsOneNewMatch()
    {
        var detector = new MatchWindowDetector();
        var m1 = CreateReplay("10", "Teammate Invitation", "FriendA", 20, 10);
        var m2 = CreateReplay("10", "Teammate Invitation", "FriendA", 20, 15);
        var m3 = CreateReplay("10", "Teammate Invitation", "FriendA", 20, 20);
        var m3Repeat = CreateReplay("10", "Teammate Invitation", "FriendA", 20, 20);

        var baseline = detector.BuildBaselineWindow([m3, m2, m1]);

        // Next poll shifts to [m3Repeat, m3, m2]
        var result = detector.DetectNewMatches(baseline, [m3Repeat, m3, m2]);

        Assert.Single(result.NewMatchesOldestFirst);
        Assert.Equal(20, result.NewMatchesOldestFirst[0].MatchTime.Minute);
    }

    [Fact]
    public void DetectNewMatches_NoChanges_ReturnsEmpty()
    {
        var detector = new MatchWindowDetector();
        var m1 = CreateReplay("10", "Arena of Champions", "Opp1", 20, 10);
        var m2 = CreateReplay("40005", "Duel", "NPC", 20, 19, isWin: false);

        var baseline = detector.BuildBaselineWindow([m2, m1]);
        var result = detector.DetectNewMatches(baseline, [m2, m1]);

        Assert.Empty(result.NewMatchesOldestFirst);
        Assert.Equal(baseline, result.UpdatedWindowOldestFirst);
    }

    [Fact]
    public void DetectNewMatches_AllThreeMatchesNew_ReturnsAllThreeOldestToNewest()
    {
        var detector = new MatchWindowDetector();
        var old1 = CreateReplay("10", "Arena of Champions", "Old1", 19, 00);
        var n1 = CreateReplay("10", "Matching Mode", "New1", 20, 01);
        var n2 = CreateReplay("40005", "Duel", "NPC", 20, 05, isWin: false);
        var n3 = CreateReplay("25", "Heated Battle Mode", "New3", 20, 10);

        var baseline = detector.BuildBaselineWindow([old1]);
        var result = detector.DetectNewMatches(baseline, [n3, n2, n1]);

        Assert.Equal(3, result.NewMatchesOldestFirst.Count);
        Assert.Equal("New1", result.NewMatchesOldestFirst[0].Opposite.Name);
        Assert.Equal("NPC", result.NewMatchesOldestFirst[1].Opposite.Name);
        Assert.Equal("New3", result.NewMatchesOldestFirst[2].Opposite.Name);
    }

    [Theory]
    [InlineData("Matching Mode", true)]
    [InlineData("Arena of Champions", true)]
    [InlineData("Teammate Invitation", true)]
    [InlineData("arena of champions", true)]
    [InlineData("Duel", false)]
    [InlineData("Heated Battle Mode", false)]
    [InlineData("Unknown Event Mode", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void WhitelistFilter_ClassifiesModesCorrectly(string? matchType, bool expected)
    {
        var filter = new MatchTypeWhitelistFilter(Options.Create(new MatchTrackingOptions()));

        Assert.Equal(expected, filter.IsWhitelisted(matchType));
    }

    [Theory]
    [InlineData("Teammate Invitation", true)]
    [InlineData("teammate invitation", true)]
    [InlineData("Matching Mode", false)]
    [InlineData("Arena of Champions", false)]
    [InlineData("Duel", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void WhitelistFilter_IsToggleable_RestrictsExclusionToToggleableModes(string? matchType, bool expected)
    {
        var filter = new MatchTypeWhitelistFilter(Options.Create(new MatchTrackingOptions()));

        Assert.Equal(expected, filter.IsToggleable(matchType));
    }
}
