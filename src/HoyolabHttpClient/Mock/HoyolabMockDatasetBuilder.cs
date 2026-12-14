using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using HoyolabHttpClient.Configuration;
using HoyolabHttpClient.Models;
using HoyolabHttpClient.Responses.GcgBasicInfo;

namespace HoyolabHttpClient.Mock;

public sealed record MockCardBaseline(
    int Id,
    string Name,
    string CardType,
    int LiveUseCount,
    int LiveProficiency,
    IReadOnlyList<string> Tags
);

public static class HoyolabMockDatasetBuilder
{
    public static IReadOnlyList<MockCardBaseline> BaselineCards { get; } =
    [
        // Characters (sum LiveUseCount = 198 -> 66 games; sum LiveProficiency = 126 -> 42 wins)
        new(1211, "Furina", "CardTypeCharacter", 48, 35, ["Hydro", "Sword"]),
        new(1303, "Bennett", "CardTypeCharacter", 42, 29, ["Pyro", "Sword"]),
        new(1703, "Nahida", "CardTypeCharacter", 36, 24, ["Dendro", "Catalyst"]),
        new(1401, "Fischl", "CardTypeCharacter", 30, 18, ["Electro", "Bow"]),
        new(1503, "Zhongli", "CardTypeCharacter", 24, 13, ["Geo", "Polearm"]),
        new(1105, "Ganyu", "CardTypeCharacter", 18, 7, ["Cryo", "Bow"]),

        // Action cards
        new(332002, "The Bestest Travel Companion!", "CardTypeEvent", 110, 0, ["Event"]),
        new(332004, "Changing Shifts", "CardTypeEvent", 96, 0, ["Event"]),
        new(332006, "Strategize", "CardTypeEvent", 88, 0, ["Event"]),
        new(321001, "Paimon", "CardTypeAssist", 74, 0, ["Companion"]),
        new(311501, "Sacrificial Sword", "CardTypeModify", 62, 0, ["Weapon"]),
        new(330001, "Covenant of Rock", "CardTypeEvent", 48, 0, ["Arcane Legend"])
    ];

    public static Responses.GcgCardList.Response BuildGcgCardListResponse(HoyolabMockOptions options)
    {
        var cards = BaselineCards.Select(c => new Card
        {
            Id = c.Id,
            Name = c.Name,
            Image = string.Empty,
            Desc = $"Synthetic mock card metadata for {c.Name}.",
            CardType = c.CardType,
            Num = c.CardType == "CardTypeCharacter" ? 1 : 2,
            Tags = c.Tags,
            Proficiency = c.LiveProficiency,
            UseCount = c.LiveUseCount,
            Hp = c.CardType == "CardTypeCharacter" ? 10 : 0,
            CardSkills = [],
            ActionCost = [],
            CardSources = [],
            RankId = 0,
            DeckRecommend = string.Empty,
            CardWiki = string.Empty,
            Icon = string.Empty,
            LargeIcon = string.Empty,
            Category = string.Empty
        }).ToList();

        return new Responses.GcgCardList.Response
        {
            Retcode = 0,
            Message = "OK",
            Data = new Responses.GcgCardList.Data
            {
                CardList = cards,
                IsLast = true,
                NextOffset = 0,
                Stats = new Responses.GcgCardList.Stats
                {
                    Level = 10,
                    Nickname = options.MockNickname,
                    AvatarCardNumGained = 60,
                    AvatarCardNumTotal = 65,
                    ActionCardNumGained = 180,
                    ActionCardNumTotal = 200
                }
            }
        };
    }

    public static Responses.GcgBasicInfo.Response BuildGcgBasicInfoResponse(
        HoyolabMockOptions options,
        DateTimeOffset? nowUtc = null)
    {
        var replays = BuildRecentReplays(options, nowUtc ?? DateTimeOffset.UtcNow);
        return new Responses.GcgBasicInfo.Response
        {
            Retcode = 0,
            Message = "OK",
            Data = new Responses.GcgBasicInfo.Data
            {
                Level = 10,
                Nickname = options.MockNickname,
                AvatarCardNumGained = 60,
                AvatarCardNumTotal = 65,
                ActionCardNumGained = 180,
                ActionCardNumTotal = 200,
                Covers = [],
                Replays = replays,
                IsHideCovers = false,
                IsHideReplays = false
            }
        };
    }

    public static Responses.GcgMatchList.Response BuildGcgMatchListResponse(
        HoyolabMockOptions options,
        DateTimeOffset? nowUtc = null)
    {
        var replays = BuildRecentReplays(options, nowUtc ?? DateTimeOffset.UtcNow);
        return new Responses.GcgMatchList.Response
        {
            Retcode = 0,
            Message = "OK",
            Data = new Responses.GcgMatchList.Data
            {
                RecentMatches = replays,
                FavouriteMatches = []
            }
        };
    }

    public static Responses.DeckList.Response BuildDeckListResponse(HoyolabMockOptions options)
    {
        return new Responses.DeckList.Response
        {
            Retcode = 0,
            Message = "OK",
            Data = new Responses.DeckList.Data
            {
                RoleId = options.MockGameRoleId,
                Level = 10,
                Nickname = options.MockNickname,
                DeckList =
                [
                    new Deck
                    {
                        Name = "Furina Hyperbloom",
                        AvatarCards =
                        [
                            new AvatarCard { Id = 1211, Name = "Furina" },
                            new AvatarCard { Id = 1703, Name = "Nahida" },
                            new AvatarCard { Id = 1401, Name = "Fischl" }
                        ],
                        ShareCode = "AxBwCxDxExFxGxHxIxJxKxLx"
                    },
                    new Deck
                    {
                        Name = "Bennett Melt",
                        AvatarCards =
                        [
                            new AvatarCard { Id = 1303, Name = "Bennett" },
                            new AvatarCard { Id = 1105, Name = "Ganyu" },
                            new AvatarCard { Id = 1503, Name = "Zhongli" }
                        ],
                        ShareCode = "BxCwDxExFxGxHxIxJxKxLxMx"
                    }
                ]
            }
        };
    }

    public static Responses.GameRecordCard.Response BuildGameRecordCardResponse(HoyolabMockOptions options)
    {
        var regionName = options.MockRegion switch
        {
            "os_usa" => "America Server",
            "os_euro" => "Europe Server",
            "os_cht" => "TW, HK, MO Server",
            _ => "Asia Server"
        };

        return new Responses.GameRecordCard.Response
        {
            Retcode = 0,
            Message = "OK",
            Data = new Responses.GameRecordCard.Data
            {
                List =
                [
                    new Responses.GameRecordCard.GameRecord
                    {
                        GameId = 2,
                        GameName = "Genshin Impact",
                        GameRoleId = options.MockGameRoleId,
                        HasRole = true,
                        IsPublic = true,
                        Level = 60,
                        Nickname = options.MockNickname,
                        Region = options.MockRegion,
                        RegionName = regionName,
                        BackgroundColor = "#1f2430",
                        BackgroundImage = string.Empty,
                        BackgroundImageV2 = string.Empty,
                        Data = new JsonArray(),
                        DataSwitches = new JsonArray(),
                        H5DataSwitches = new JsonArray(),
                        Logo = string.Empty,
                        Url = string.Empty
                    }
                ]
            }
        };
    }

    private static IReadOnlyList<Replay> BuildRecentReplays(HoyolabMockOptions options, DateTimeOffset nowUtc)
    {
        var specs = new (string MatchType, string Opponent, bool IsWin, int HoursAgo)[]
        {
            ("Matching Mode", "CynoMain", true, 1),
            ("Arena of Champions", "KazuhaEnjoyer", true, 3),
            ("Matching Mode", "MonaMaster", false, 6),
            ("Teammate Invitation", "FischlBot", true, 12),
            ("Arena of Champions", "VentiTactician", false, 18)
        };

        var replays = new List<Replay>(specs.Length);
        for (var i = 0; i < specs.Length; i++)
        {
            var spec = specs[i];
            var matchTime = nowUtc.AddHours(-spec.HoursAgo);
            replays.Add(new Replay
            {
                GameId = $"mock-match-{i + 1:000}",
                MatchType = spec.MatchType,
                IsWin = spec.IsWin,
                Self = new PlayerInfo
                {
                    Name = options.MockNickname,
                    Linups = [],
                    IsOverflow = false
                },
                Opposite = new PlayerInfo
                {
                    Name = spec.Opponent,
                    Linups = [],
                    IsOverflow = false
                },
                MatchTime = new MatchTime
                {
                    Year = matchTime.Year,
                    Month = matchTime.Month,
                    Day = matchTime.Day,
                    Hour = matchTime.Hour,
                    Minute = matchTime.Minute,
                    Second = matchTime.Second
                }
            });
        }

        return replays;
    }
}
