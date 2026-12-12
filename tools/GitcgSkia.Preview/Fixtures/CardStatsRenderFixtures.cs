using GitcgSharp.Shared.ImageCreators.CardStats.Abstractions;

namespace GitcgSkia.Preview.Fixtures;

/// <summary>
/// Deterministic offline card-statistics fixtures covering standard Dashboard/Charts layouts
/// and edge cases (empty win-rate lists, long names, failing icons, sparse trends, overlapping points).
/// </summary>
public static class CardStatsRenderFixtures
{
    private static readonly DateTimeOffset BaseDate = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    public static CardStatsRenderData CreateStandardStats()
    {
        List<CardStatRenderItem> chars =
        [
            new(1211, "Furina", "CardTypeCharacter", "https://example.invalid/char/hydro_furina.png", 42, 31, 31f / 42f),
            new(1303, "Bennett", "CardTypeCharacter", "https://example.invalid/char/pyro_bennett.png", 36, 25, 25f / 36f),
            new(1703, "Nahida", "CardTypeCharacter", "https://example.invalid/char/dendro_nahida.png", 28, 18, 18f / 28f),
            new(1401, "Fischl", "CardTypeCharacter", "https://example.invalid/char/electro_fischl.png", 24, 13, 13f / 24f),
            new(1503, "Zhongli", "CardTypeCharacter", "https://example.invalid/char/geo_zhongli.png", 19, 8, 8f / 19f),
            new(1105, "Ganyu", "CardTypeCharacter", "https://example.invalid/char/cryo_ganyu.png", 14, 5, 5f / 14f)
        ];

        List<CardStatRenderItem> actions =
        [
            new(332002, "The Bestest Travel Companion!", "CardTypeEvent", "https://example.invalid/action/unaligned_bestest.png", 96, 0, 0f),
            new(332004, "Changing Shifts", "CardTypeEvent", "https://example.invalid/action/anemo_shifts.png", 84, 0, 0f),
            new(332006, "Strategize", "CardTypeEvent", "https://example.invalid/action/hydro_strat.png", 78, 0, 0f),
            new(321001, "Paimon", "CardTypeAssist", "https://example.invalid/action/anemo_paimon.png", 64, 0, 0f),
            new(311501, "Sacrificial Sword", "CardTypeModify", "https://example.invalid/action/hydro_sword.png", 52, 0, 0f),
            new(330001, "Covenant of Rock", "CardTypeEvent", "https://example.invalid/action/arcane_rock.png", 40, 0, 0f)
        ];

        List<SnapshotTrendPoint> trend =
        [
            new("12-01", BaseDate, 20, 10, 0.50f),
            new("12-03", BaseDate.AddDays(2), 45, 26, 26f / 45f),
            new("12-05", BaseDate.AddDays(4), 72, 46, 46f / 72f),
            new("12-07", BaseDate.AddDays(6), 95, 58, 58f / 95f),
            new("Present", BaseDate.AddDays(8), 120, 78, 78f / 120f)
        ];

        return new CardStatsRenderData(
            Nickname: "Traveler",
            Uid: "800000001",
            PeriodDescription: "Version 5.6 (5.6 to Present)",
            TotalGames: 120,
            TotalWins: 78,
            OverallWinRate: 78f / 120f,
            MinUseCountThreshold: 5,
            IsPercentThreshold: true,
            MinUseCountInput: "5%",
            BestWinRateCharacters: chars.OrderByDescending(c => c.WinRate).ToList(),
            LowestWinRateCharacters: chars.OrderBy(c => c.WinRate).ToList(),
            TopUseCharacters: chars.OrderByDescending(c => c.UseCount).ToList(),
            TopUseActions: actions,
            UsedCharacters: chars,
            SnapshotTrend: trend
        );
    }

    public static CardStatsRenderData CreateEdgeCaseStats()
    {
        List<CardStatRenderItem> chars =
        [
            new(1101, "Furina", "CardTypeCharacter", "https://example.invalid/char/broken.png", 20, 14, 0.70f),
            new(1102, "Nahida", "CardTypeCharacter", "https://example.invalid/char/corrupt.png", 20, 14, 0.70f),
            new(1103, "Zhongli", "CardTypeCharacter", "", 20, 14, 0.70f),
            new(1104, "Keqing With A Very Long Character Name To Test Truncation", "CardTypeCharacter", "https://example.invalid/char/electro_keqing.png", 10, 3, 0.30f)
        ];

        List<CardStatRenderItem> actions =
        [
            new(311001, "The Bestest Travel Companion With An Extra Long Card Title", "CardTypeEvent", "https://example.invalid/action/unaligned_bestest.png", 90, 0, 0f),
            new(311002, "Broken Action", "CardTypeEvent", "https://example.invalid/action/broken_action.png", 76, 0, 0f)
        ];

        return new CardStatsRenderData(
            Nickname: "TravelerWithLongNickname",
            Uid: "800000002",
            PeriodDescription: "Last 7 Days",
            TotalGames: 40,
            TotalWins: 22,
            OverallWinRate: 22f / 40f,
            MinUseCountThreshold: 25,
            IsPercentThreshold: false,
            MinUseCountInput: "25",
            BestWinRateCharacters: [],
            LowestWinRateCharacters: [],
            TopUseCharacters: chars,
            TopUseActions: actions,
            UsedCharacters: chars,
            SnapshotTrend: [new("Present", BaseDate, 40, 22, 22f / 40f)]
        );
    }
}
