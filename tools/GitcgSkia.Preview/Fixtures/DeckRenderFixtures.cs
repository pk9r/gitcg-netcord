using HoyolabHttpClient.Extensions;
using HoyolabHttpClient.Models;
using Action = HoyolabHttpClient.Models.Action;

namespace GitcgSkia.Preview.Fixtures;

/// <summary>
/// Deterministic offline deck fixtures covering standard decks, Arcane Legend borders,
/// dual-skill action cards, and multi-deck comparisons.
/// </summary>
public static class DeckRenderFixtures
{
    public static DeckData CreateStandardDeck()
    {
        List<Role> roles =
        [
            CreateRole(1211, "Furina", "hydro"),
            CreateRole(1303, "Bennett", "pyro"),
            CreateRole(1401, "Fischl", "electro")
        ];

        List<Action> actions = [];
        // 1 Arcane Legend card (max 1 per deck)
        actions.Add(CreateAction(
            330001,
            "Covenant of Rock",
            "arcane_rock",
            SkillElements.ArcaneLegend.Value,
            skillValue: 1,
            cardTags: ["7"]));

        // 2x Dual-skill action card (Pyro + Unaligned)
        AddCopies(actions, count: 2, CreateAction(
            312019,
            "Heart of Khvarena",
            "pyro_dual",
            SkillElements.Pyro.Value,
            skillValue: 2,
            skillElement2: SkillElements.Unaligned.Value,
            skillValue2: 1));

        // 2x Long-name wrapping card
        AddCopies(actions, count: 2, CreateAction(
            332002,
            "The Bestest Travel Companion!",
            "unaligned_bestest",
            SkillElements.Unaligned.Value,
            skillValue: 2));

        AddCopies(actions, count: 2, CreateAction(311501, "Sacrificial Sword", "hydro_sword", SkillElements.Aligned.Value, 3));
        AddCopies(actions, count: 2, CreateAction(312003, "Tenacity of the Millelith", "geo_tenacity", SkillElements.Aligned.Value, 3));
        AddCopies(actions, count: 2, CreateAction(321001, "Paimon", "anemo_paimon", SkillElements.Aligned.Value, 3));
        AddCopies(actions, count: 2, CreateAction(321007, "Liben", "geo_liben", SkillElements.Unaligned.Value, 0));
        AddCopies(actions, count: 2, CreateAction(322001, "Jade Chamber", "geo_jade", SkillElements.Aligned.Value, 0));
        AddCopies(actions, count: 2, CreateAction(331101, "Elemental Resonance: Woven Waters", "hydro_res", SkillElements.Hydro.Value, 0));
        AddCopies(actions, count: 2, CreateAction(332004, "Changing Shifts", "anemo_shifts", SkillElements.Aligned.Value, 0));
        AddCopies(actions, count: 2, CreateAction(332005, "Leave It to Me!", "cryo_leave", SkillElements.Aligned.Value, 0));
        AddCopies(actions, count: 2, CreateAction(332006, "Strategize", "hydro_strat", SkillElements.Aligned.Value, 1));
        AddCopies(actions, count: 2, CreateAction(332008, "I Haven't Lost Yet!", "pyro_lost", SkillElements.Aligned.Value, 0));
        AddCopies(actions, count: 2, CreateAction(332010, "Quick Knit", "dendro_knit", SkillElements.Aligned.Value, 1));
        AddCopies(actions, count: 2, CreateAction(333001, "Lotus Flower Crisp", "cryo_lotus", SkillElements.Aligned.Value, 1));
        actions.Add(CreateAction(333004, "Sweet Madame", "pyro_madame", SkillElements.Unaligned.Value, 0));

        return new DeckData(roles, actions);
    }

    public static DeckData CreateAlternateDeck()
    {
        List<Role> roles =
        [
            CreateRole(1703, "Nahida", "dendro"),
            CreateRole(1105, "Ganyu", "cryo"),
            CreateRole(1503, "Zhongli", "geo")
        ];

        List<Action> actions = [];
        actions.Add(CreateAction(
            330002,
            "Fresh Wind of Freedom",
            "arcane_wind",
            SkillElements.ArcaneLegend.Value,
            skillValue: 1,
            cardTags: ["7"]));

        AddCopies(actions, 2, CreateAction(312011, "Gilded Dreams", "dendro_gilded", SkillElements.Dendro.Value, 3));
        AddCopies(actions, 2, CreateAction(311102, "Amos' Bow", "cryo_amos", SkillElements.Cyro.Value, 3));
        AddCopies(actions, 2, CreateAction(311402, "Vortex Vanquisher", "geo_vortex", SkillElements.Geo.Value, 3));
        AddCopies(actions, 2, CreateAction(321008, "Timmie", "anemo_timmie", SkillElements.Aligned.Value, 0));
        AddCopies(actions, 2, CreateAction(321011, "Vanarana", "dendro_vanarana", SkillElements.Aligned.Value, 0));
        AddCopies(actions, 2, CreateAction(322014, "Sumeru City", "dendro_sumeru", SkillElements.Unaligned.Value, 2));
        AddCopies(actions, 2, CreateAction(332004, "Changing Shifts", "anemo_shifts", SkillElements.Aligned.Value, 0));
        AddCopies(actions, 2, CreateAction(332006, "Strategize", "hydro_strat", SkillElements.Aligned.Value, 1));
        AddCopies(actions, 2, CreateAction(332018, "Heavy Strike", "geo_strike", SkillElements.Aligned.Value, 1));
        AddCopies(actions, 2, CreateAction(332020, "Toss-Up", "electro_toss", SkillElements.Aligned.Value, 0));
        AddCopies(actions, 2, CreateAction(333002, "Adeptus' Temptation", "geo_adeptus", SkillElements.Unaligned.Value, 2));
        AddCopies(actions, 2, CreateAction(333005, "Mondstadt Hash Brown", "anemo_hash", SkillElements.Aligned.Value, 1));
        AddCopies(actions, 2, CreateAction(333009, "Tandoori Roast Chicken", "pyro_chicken", SkillElements.Unaligned.Value, 2));
        AddCopies(actions, 2, CreateAction(332005, "Leave It to Me!", "cryo_leave", SkillElements.Aligned.Value, 0));
        actions.Add(CreateAction(332012, "Send Off", "electro_sendoff", SkillElements.Unaligned.Value, 2));

        return new DeckData(roles, actions);
    }

    private static Role CreateRole(int id, string name, string elementTag)
        => new()
        {
            Element = id,
            Hp = 10,
            SkillCost = 3,
            Basic = new Basic
            {
                ItemId = id,
                Name = name,
                Icon = $"https://example.invalid/role/{elementTag}_{name.ToLowerInvariant()}.png",
                IconSmall = $"https://example.invalid/role/{elementTag}_{name.ToLowerInvariant()}_small.png",
                WikiUrl = $"https://example.invalid/wiki/{id}",
                MaxCnt = 1
            }
        };

    private static Action CreateAction(
        int id,
        string name,
        string slug,
        string skillElement,
        int skillValue,
        string[]? cardTags = null,
        string? skillElement2 = null,
        int skillValue2 = 0
    ) => new()
    {
        CardTags = cardTags ?? [],
        SkillElement = skillElement,
        SkillValue = skillValue,
        SkillElement2 = skillElement2 ?? string.Empty,
        SkillValue2 = skillValue2,
        EnergyCost = 0,
        CardType = 1,
        Basic = new Basic
        {
            ItemId = id,
            Name = name,
            Icon = $"https://example.invalid/action/{slug}.png",
            IconSmall = $"https://example.invalid/action/{slug}_small.png",
            WikiUrl = $"https://example.invalid/wiki/{id}",
            MaxCnt = 2
        }
    };

    private static void AddCopies(List<Action> list, int count, Action card)
    {
        for (var i = 0; i < count; i++)
        {
            list.Add(card);
        }
    }
}
