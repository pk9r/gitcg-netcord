namespace GitcgNetCord.Tournament.Components.StarCup.Models;

public static class StarCupMockData
{
    private static readonly IReadOnlyList<DeckCardEntry> SampleCardsA =
    [
        new("Scepter of the Scarlet Sands", 2, "Equipment"),
        new("Aquila Favonia", 1, "Equipment"),
        new("Gilded Dreams", 2, "Equipment"),
        new("Marechaussee Hunter", 1, "Equipment"),
        new("Paimon", 2, "Support"),
        new("Liben", 2, "Support"),
        new("Vanarana", 2, "Support"),
        new("Seed Dispensary", 1, "Support"),
        new("Golden House", 1, "Support"),
        new("Elemental Resonance: Woven Thunder", 2, "Event"),
        new("Elemental Resonance: High Voltage", 2, "Event"),
        new("The Bestest Travel Companion!", 2, "Event"),
        new("Changing Shifts", 2, "Event"),
        new("Leave It to Me!", 2, "Event"),
        new("I Haven't Lost Yet!", 2, "Event"),
        new("Lotus Flower Crisp", 2, "Event"),
        new("Northern Smoked Chicken", 1, "Event"),
        new("In Every House a Stove", 1, "Arcane")
    ];

    private static readonly IReadOnlyList<DeckCardEntry> SampleCardsB =
    [
        new("Tome of the Eternal Flow", 2, "Equipment"),
        new("Tenacity of the Millelith", 2, "Equipment"),
        new("Emblem of Severed Fate", 1, "Equipment"),
        new("Dunyarzad", 2, "Support"),
        new("Timaeus", 2, "Support"),
        new("Wagner", 1, "Support"),
        new("Seirai Island", 2, "Support"),
        new("Dawn Winery", 1, "Support"),
        new("Elemental Resonance: Woven Waters", 2, "Event"),
        new("Elemental Resonance: Soothing Water", 2, "Event"),
        new("Strategize", 2, "Event"),
        new("Send Off", 2, "Event"),
        new("Calx's Arts", 2, "Event"),
        new("Sweet Madame", 2, "Event"),
        new("Mondstadt Hash Brown", 2, "Event"),
        new("Quick Knit", 2, "Event"),
        new("Covenant of Rock", 1, "Arcane")
    ];

    private static readonly IReadOnlyList<DeckCardEntry> SampleCardsC =
    [
        new("Wolf's Gravestone", 2, "Equipment"),
        new("Crimson Witch of Flames", 2, "Equipment"),
        new("Searing Crown", 1, "Equipment"),
        new("Yayoi Nanatsuki", 2, "Support"),
        new("Paimon", 2, "Support"),
        new("Liyue Harbor Wharf", 2, "Support"),
        new("Elemental Resonance: Fervent Flames", 2, "Event"),
        new("Elemental Resonance: Woven Flames", 2, "Event"),
        new("Toss-Up", 2, "Event"),
        new("Starsigns", 2, "Event"),
        new("Leave It to Me!", 2, "Event"),
        new("Changing Shifts", 2, "Event"),
        new("When the Crane Returned", 2, "Event"),
        new("Adeptus' Temptation", 2, "Event"),
        new("Sweet Madame", 2, "Event"),
        new("Ancient Courtyard", 1, "Arcane")
    ];

    public static StarCupBroadcastSnapshot CreateInitialSnapshot()
    {
        var branding = new StarCupBrandingConfig(
            Title: "STAR CUP OPEN: WINTER MOON",
            Subtitle: "Hội Quán Đuôi Mèo · Season Winter Moon",
            PrimaryHex: "#6366f1",
            AccentHex: "#7dd3fc",
            LogoUrl: string.Empty,
            LowerThirdLeft: "HỘI QUÁN ĐUÔI MÈO · LIVE BROADCAST",
            LowerThirdRight: "fb.com/HoiQuanDuoiMeo · #StarCupWinterMoon"
        );

        var grandFinalCheckmate = new StarCupMatchView(
            Id: "gf-checkmate",
            StageLabelVi: "Play-off Chạm Trán Teyvat",
            StageLabelEn: "Teyvat Showdown Play-offs",
            RoundLabelVi: "CHUNG KẾT · VÁN 5",
            RoundLabelEn: "GRAND FINAL · GAME 5",
            Format: StarCupMatchFormat.GrandFinalCrownBo5Bo7,
            GameNumber: 5,
            GameDeckRuleVi: "Chọn Tự Do (Ẩn → Lật đồng thời)",
            GameDeckRuleEn: "Free Pick (Blind → Simultaneous Reveal)",
            TimerRemainingSeconds: null,
            IsOverdue: false,
            AreInitialDecksRevealed: true,
            CrownHolder: PlayerSide.Left,
            CheckmateFor: PlayerSide.Left,
            IsSuddenDeathGame7: false,
            LeftPlayer: new StarCupPlayerView(
                Id: "p-left",
                Name: "Lữ Khách Bắc",
                Uid: "801234567",
                SeedTag: "UB #1",
                BracketOrigin: "Upper Bracket",
                SeriesWins: 2,
                Initials: "LB",
                Decks:
                [
                    new("l-d1", "D1", "F0BA7oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdAA", DeckSlotStatus.Won,
                        [new("Clorinde", "Electro", "CL"), new("Fischl", "Electro", "FS"), new("Chevreuse", "Pyro", "CH")],
                        SampleCardsA),
                    new("l-d2", "D2", "AXBw4oQQEVAx8TMPCEBQ9JcPCWDQ+cAPDXDwC7oQDaEQDLoQDdAA7rYPDWAg9ZIPDFAA", DeckSlotStatus.Active,
                        [new("Neuvillette", "Hydro", "NV"), new("Furina", "Hydro", "FR"), new("Layla", "Cryo", "LY")],
                        SampleCardsB)
                ]
            ),
            RightPlayer: new StarCupPlayerView(
                Id: "p-right",
                Name: "Mèo Đuôi Bạc",
                Uid: "809876543",
                SeedTag: "LB #1",
                BracketOrigin: "Lower Bracket",
                SeriesWins: 2,
                Initials: "MB",
                Decks:
                [
                    new("r-d1", "D1", "G1CA5oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdBB", DeckSlotStatus.Won,
                        [new("Lyney", "Pyro", "LN"), new("Bennett", "Pyro", "BN"), new("Zhongli", "Geo", "ZL")],
                        SampleCardsC),
                    new("r-d2", "D2", "H2DB6oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdCC", DeckSlotStatus.Active,
                        [new("Nahida", "Dendro", "NH"), new("Raiden", "Electro", "RD"), new("Kazuha", "Anemo", "KZ")],
                        SampleCardsA)
                ]
            ),
            Armageddon: null,
            CasterNotes: "Nhánh Trên đang cầm Vương Miện Thiên Tài ở tỷ số 2–2: thắng ván 5 là vô địch ngay! Nếu Mèo Đuôi Bạc thắng, họ sẽ lên 3–2 và cướp Vương Miện sang ván 6 (Swap G5)."
        );

        var grandFinalG7 = new StarCupMatchView(
            Id: "gf-g7-armageddon",
            StageLabelVi: "Play-off Chạm Trán Teyvat",
            StageLabelEn: "Teyvat Showdown Play-offs",
            RoundLabelVi: "CHUNG KẾT · VÁN 7",
            RoundLabelEn: "GRAND FINAL · GAME 7",
            Format: StarCupMatchFormat.GrandFinalCrownBo5Bo7,
            GameNumber: 7,
            GameDeckRuleVi: "ARMAGEDDON · Sudden Death (Thắng là Vô Địch)",
            GameDeckRuleEn: "ARMAGEDDON · Sudden Death (Winner Takes All)",
            TimerRemainingSeconds: null,
            IsOverdue: false,
            AreInitialDecksRevealed: true,
            CrownHolder: PlayerSide.Left,
            CheckmateFor: null,
            IsSuddenDeathGame7: true,
            LeftPlayer: new StarCupPlayerView(
                Id: "p-left",
                Name: "Lữ Khách Bắc",
                Uid: "801234567",
                SeedTag: "UB #1",
                BracketOrigin: "Upper Bracket",
                SeriesWins: 3,
                Initials: "LB",
                Decks:
                [
                    new("l7-d1", "D1", "F0BA7oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdAA", DeckSlotStatus.Won,
                        [new("Clorinde", "Electro", "CL"), new("Fischl", "Electro", "FS"), new("Chevreuse", "Pyro", "CH")],
                        SampleCardsA),
                    new("l7-d2", "D2", "AXBw4oQQEVAx8TMPCEBQ9JcPCWDQ+cAPDXDwC7oQDaEQDLoQDdAA7rYPDWAg9ZIPDFAA", DeckSlotStatus.Remaining,
                        [new("Neuvillette", "Hydro", "NV"), new("Furina", "Hydro", "FR"), new("Layla", "Cryo", "LY")],
                        SampleCardsB),
                    new("l7-d3", "D3", "J9ZZ8oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdDD", DeckSlotStatus.Active,
                        [new("Arlecchino", "Pyro", "AR"), new("Emilie", "Dendro", "EM"), new("Yelan", "Hydro", "YL")],
                        SampleCardsC, IsOptionalDeck3: true, IsHiddenUntilReveal: false)
                ]
            ),
            RightPlayer: new StarCupPlayerView(
                Id: "p-right",
                Name: "Mèo Đuôi Bạc",
                Uid: "809876543",
                SeedTag: "LB #1",
                BracketOrigin: "Lower Bracket",
                SeriesWins: 3,
                Initials: "MB",
                Decks:
                [
                    new("r7-d1", "D1", "G1CA5oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdBB", DeckSlotStatus.Active,
                        [new("Lyney", "Pyro", "LN"), new("Bennett", "Pyro", "BN"), new("Zhongli", "Geo", "ZL")],
                        SampleCardsC),
                    new("r7-d2", "D2", "H2DB6oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdCC", DeckSlotStatus.Won,
                        [new("Nahida", "Dendro", "NH"), new("Raiden", "Electro", "RD"), new("Kazuha", "Anemo", "KZ")],
                        SampleCardsA)
                ]
            ),
            Armageddon: new StarCupArmageddonView(
                IsActive: true,
                AuctionMode: "Manual",
                StartingRoundLimit: 15,
                FirstBidderName: "Mèo Đuôi Bạc",
                WinnerName: "Lữ Khách Bắc",
                WinnerSide: PlayerSide.Left,
                BidRoundLimit: 10,
                CurrentRound: 9,
                IsDeck3Revealed: true
            ),
            CasterNotes: "Ván 7 sinh tử 3–3! ĐÃ ẨN badge Chiếu Tướng để khán giả không nhầm lẫn: thắng ván 7 là vô địch ngay. Lữ Khách Bắc thắng đấu giá ở mốc 10 hiệp và mang Deck 3 bí mật."
        );

        var bo3SwapArmageddon = new StarCupMatchView(
            Id: "bo3-armageddon",
            StageLabelVi: "Play-off Chạm Trán Teyvat",
            StageLabelEn: "Teyvat Showdown Play-offs",
            RoundLabelVi: "BÁN KẾT · VÁN 3",
            RoundLabelEn: "SEMIFINAL · GAME 3",
            Format: StarCupMatchFormat.Bo3SwapArmageddon,
            GameNumber: 3,
            GameDeckRuleVi: "ARMAGEDDON · Deck 3 đang ẩn trước giờ G",
            GameDeckRuleEn: "ARMAGEDDON · Optional Deck 3 Hidden",
            TimerRemainingSeconds: null,
            IsOverdue: false,
            AreInitialDecksRevealed: true,
            CrownHolder: null,
            CheckmateFor: null,
            IsSuddenDeathGame7: false,
            LeftPlayer: new StarCupPlayerView(
                Id: "p-hn",
                Name: "Hàn Nguyệt",
                Uid: "812223344",
                SeedTag: "SEED #3",
                BracketOrigin: "Star Bracket",
                SeriesWins: 1,
                Initials: "HN",
                Decks:
                [
                    new("hn-d1", "D1", "K1AA1oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdEE", DeckSlotStatus.Won,
                        [new("Wriothesley", "Cryo", "WR"), new("Shenhe", "Cryo", "SH"), new("Yelan", "Hydro", "YL")],
                        SampleCardsB),
                    new("hn-d2", "D2", "K2BB2oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdFF", DeckSlotStatus.Remaining,
                        [new("Navia", "Geo", "NV"), new("Chiori", "Geo", "CH"), new("Bennett", "Pyro", "BN")],
                        SampleCardsC)
                ]
            ),
            RightPlayer: new StarCupPlayerView(
                Id: "p-th",
                Name: "Tinh Hà",
                Uid: "815556677",
                SeedTag: "SEED #6",
                BracketOrigin: "Challenger",
                SeriesWins: 1,
                Initials: "TH",
                Decks:
                [
                    new("th-d1", "D1", "M1CC3oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdGG", DeckSlotStatus.Remaining,
                        [new("Mona", "Hydro", "MN"), new("Wanderer", "Anemo", "WD"), new("Fatui Agent", "Pyro", "FA")],
                        SampleCardsA),
                    new("th-d2", "D2", "M2DD4oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdHH", DeckSlotStatus.Won,
                        [new("Kinich", "Dendro", "KN"), new("Dehya", "Pyro", "DH"), new("Emilie", "Dendro", "EM")],
                        SampleCardsC),
                    new("th-d3", "D3", "M3EE5oEQERBx8TMPCEBQ83cPCRCQ9JIPDFCw9rYPDWDg+cAPDXDwC7oQDaEQDLoQDdII", DeckSlotStatus.Hidden,
                        [new("?", "Unknown", "?"), new("?", "Unknown", "?"), new("?", "Unknown", "?")],
                        SampleCardsB, IsOptionalDeck3: true, IsHiddenUntilReveal: true)
                ]
            ),
            Armageddon: new StarCupArmageddonView(
                IsActive: true,
                AuctionMode: "Manual",
                StartingRoundLimit: 15,
                FirstBidderName: "Hàn Nguyệt",
                WinnerName: "Tinh Hà",
                WinnerSide: PlayerSide.Right,
                BidRoundLimit: 12,
                CurrentRound: 1,
                IsDeck3Revealed: false
            ),
            CasterNotes: "Tinh Hà thắng đấu giá ở mức 12 hiệp và nộp Deck 3 (chưa lật). Producer bấm nút 'Lật Deck 3' ngay trước khi vào ván 3."
        );

        var bo1Timed = new StarCupMatchView(
            Id: "bo1-qf",
            StageLabelVi: "Nhánh Ngôi Sao",
            StageLabelEn: "Star Bracket",
            RoundLabelVi: "TỨ KẾT · BO1",
            RoundLabelEn: "QUARTERFINAL · BO1",
            Format: StarCupMatchFormat.Bo1Timed40,
            GameNumber: 1,
            GameDeckRuleVi: "Trận đơn · Giới hạn 40 phút (nhắc 10p / 5p, không auto-DQ)",
            GameDeckRuleEn: "Single game · 40-min deadline (10m/5m pings, no auto-DQ)",
            TimerRemainingSeconds: 5 * 60 + 42,
            IsOverdue: false,
            AreInitialDecksRevealed: false,
            CrownHolder: null,
            CheckmateFor: null,
            IsSuddenDeathGame7: false,
            LeftPlayer: new StarCupPlayerView(
                Id: "p-bt",
                Name: "Băng Tâm",
                Uid: "823334455",
                SeedTag: "STAR #4",
                BracketOrigin: "Star Bracket",
                SeriesWins: 0,
                Initials: "BT",
                Decks:
                [
                    new("bt-d1", "D1", "", DeckSlotStatus.Hidden,
                        [new("?", "Unknown", "?"), new("?", "Unknown", "?"), new("?", "Unknown", "?")],
                        [], IsHiddenUntilReveal: true)
                ]
            ),
            RightPlayer: new StarCupPlayerView(
                Id: "p-pv",
                Name: "Phong Vấn",
                Uid: "826667788",
                SeedTag: "STAR #12",
                BracketOrigin: "Star Bracket",
                SeriesWins: 0,
                Initials: "PV",
                Decks:
                [
                    new("pv-d1", "D1", "", DeckSlotStatus.Hidden,
                        [new("?", "Unknown", "?"), new("?", "Unknown", "?"), new("?", "Unknown", "?")],
                        [], IsHiddenUntilReveal: true)
                ]
            ),
            Armageddon: null,
            CasterNotes: "Còn dưới 6 phút để báo kết quả! Bot sẽ gửi nhắc nhở tiếng Việt tại mốc 10p và 5p; quá giờ chỉ đánh dấu Overdue và tag trọng tài."
        );

        return new StarCupBroadcastSnapshot(
            Language: BroadcastLanguage.Vi,
            FeaturedMatchId: grandFinalCheckmate.Id,
            ShowCardListOnOverlay: false,
            CardListOverlaySide: PlayerSide.Left,
            CutoutPreviewMode: false,
            IsVdoEnabled: true,
            VdoNinjaEmbedUrl: "https://vdo.ninja/?view=hqdm_starcup",
            Branding: branding,
            Matches: [grandFinalCheckmate, grandFinalG7, bo3SwapArmageddon, bo1Timed]
        );
    }
}
