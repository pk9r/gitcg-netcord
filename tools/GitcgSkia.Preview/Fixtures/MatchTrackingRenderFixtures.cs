using GitcgSharp.Shared.ImageCreators.MatchTracking.Abstractions;

namespace GitcgSkia.Preview.Fixtures;

/// <summary>
/// Deterministic offline fixtures for match-card and match-tracker stats overview Skia creators.
/// </summary>
public static class MatchTrackingRenderFixtures
{
    public static MatchCardRenderData CreateVictoryMatchCard() => new(
        MatchType: "Matching Mode",
        IsWin: true,
        SelfName: "Traveler",
        OppositeName: "LyneyEnjoyer",
        SelfLineup:
        [
            new(1211, "Furina", "https://example.invalid/char/hydro_furina_small.png"),
            new(1303, "Bennett", "https://example.invalid/char/pyro_bennett_small.png"),
            new(1703, "Nahida", "https://example.invalid/char/dendro_nahida_small.png")
        ],
        OppositeLineup:
        [
            new(1310, "Lyney", "https://example.invalid/char/pyro_lyney_small.png"),
            new(1401, "Fischl", "https://example.invalid/char/electro_fischl_small.png"),
            new(1503, "Zhongli", "https://example.invalid/char/geo_zhongli_small.png")
        ],
        TimestampText: "2026/12/12 20:15",
        Uid: "800000001",
        IsStatsIncluded: true,
        IsWhitelistedMode: true
    );

    public static MatchCardRenderData CreateDefeatEdgeMatchCard() => new(
        MatchType: "Teammate Invitation",
        IsWin: false,
        SelfName: "VeryLongTravelerNicknameForTruncation",
        OppositeName: "OpponentWithExtremelyLongDisplayName",
        SelfLineup:
        [
            new(1101, "Ganyu", "https://example.invalid/char/broken.png"),
            new(1201, "Barbara", "https://example.invalid/char/corrupt.png"),
            new(1301, "Diluc With An Extra Long Character Name", "")
        ],
        OppositeLineup:
        [
            new(1401, "Fischl", "https://example.invalid/char/electro_fischl_small.png"),
            new(1503, "Zhongli", "https://example.invalid/char/geo_zhongli_small.png")
        ],
        TimestampText: "2026/12/12 21:03",
        Uid: "800000002",
        IsStatsIncluded: false,
        IsWhitelistedMode: true
    );

    public static MatchStatsOverviewRenderData CreateStandardOverview() => new(
        Uid: "800000001",
        Region: "os_asia",
        ScopeText: "Last 30 day(s)",
        TotalGames: 48,
        TotalWins: 31,
        TotalLosses: 17,
        OverallWinRate: 31f / 48f,
        IsCurrentWinStreak: true,
        CurrentStreakCount: 4,
        BestWinStreak: 7,
        WorstLossStreak: 3,
        RecentResults: [true, false, true, true, false, true, true, true, true, false],
        ModeStats:
        [
            new("Matching Mode", 30, 20, 20f / 30f),
            new("Arena of Champions", 12, 8, 8f / 12f),
            new("Teammate Invitation", 6, 3, 0.50f)
        ],
        TopLineups:
        [
            new(
                [
                    new(1211, "Furina", "https://example.invalid/char/hydro_furina_small.png"),
                    new(1303, "Bennett", "https://example.invalid/char/pyro_bennett_small.png"),
                    new(1703, "Nahida", "https://example.invalid/char/dendro_nahida_small.png")
                ],
                Games: 18,
                Wins: 13,
                WinRate: 13f / 18f
            ),
            new(
                [
                    new(1310, "Lyney", "https://example.invalid/char/pyro_lyney_small.png"),
                    new(1401, "Fischl", "https://example.invalid/char/electro_fischl_small.png"),
                    new(1503, "Zhongli", "https://example.invalid/char/geo_zhongli_small.png")
                ],
                Games: 14,
                Wins: 9,
                WinRate: 9f / 14f
            ),
            new(
                [
                    new(1105, "Ganyu", "https://example.invalid/char/cryo_ganyu_small.png"),
                    new(1503, "Zhongli", "https://example.invalid/char/geo_zhongli_small.png"),
                    new(1401, "Fischl", "https://example.invalid/char/electro_fischl_small.png")
                ],
                Games: 10,
                Wins: 4,
                WinRate: 0.40f
            )
        ]
    );

    public static MatchStatsOverviewRenderData CreateEdgeOverview() => new(
        Uid: "800000002",
        Region: "os_usa",
        ScopeText: "Mode: Matching Mode • Last 7 day(s) • Character: Furina With Long Name",
        TotalGames: 3,
        TotalWins: 1,
        TotalLosses: 2,
        OverallWinRate: 1f / 3f,
        IsCurrentWinStreak: false,
        CurrentStreakCount: 2,
        BestWinStreak: 1,
        WorstLossStreak: 2,
        RecentResults: [true, false, false],
        ModeStats: [],
        TopLineups:
        [
            new(
                [
                    new(1211, "Furina", "https://example.invalid/char/broken.png"),
                    new(1303, "Bennett", "https://example.invalid/char/corrupt.png"),
                    new(1703, "Nahida", "")
                ],
                Games: 3,
                Wins: 1,
                WinRate: 1f / 3f
            )
        ]
    );

    public static MatchCardRenderData CreateCjkMatchCard() => new(
        MatchType: "マッチング対戦",
        IsWin: true,
        SelfName: "旅人・蛍 (Traveler)",
        OppositeName: "神里綾華とクレーの対戦テスト長文ニックネーム",
        SelfLineup:
        [
            new(1211, "フリーナ", "https://example.invalid/char/hydro_furina_small.png"),
            new(1303, "ベネット", "https://example.invalid/char/pyro_bennett_small.png"),
            new(1703, "ナヒーダ", "https://example.invalid/char/dendro_nahida_small.png")
        ],
        OppositeLineup:
        [
            new(1105, "神里綾華", ""),
            new(1306, "クレー", "https://example.invalid/char/broken.png"),
            new(1503, "鍾離", "https://example.invalid/char/geo_zhongli_small.png")
        ],
        TimestampText: "2026/12/13 09:30",
        Uid: "800000003",
        IsStatsIncluded: true,
        IsWhitelistedMode: true
    );
}
