using GitcgEngine.Cards;
using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class FurinaAndScionsTests
{
    private static MatchEngine CreateEngine(
        int[] p1Roles,
        int[] p2Roles,
        int[] p1Hand,
        DiceType[] p1Dice,
        CardDefinitionRegistry registry,
        int[]? p1InitialDeck = null
    )
    {
        var baseState = GameState.Empty(MvpCurrentPack.Version, RngMode.External);
        var p1 = baseState.P1 with
        {
            ActiveCharacterIndex = 0,
            Characters = p1Roles.Select((id, slot) =>
            {
                var r = registry.GetRoleDefinition(id)!;
                return CharacterState.CreateInitial(slot, id, r.MaxHp, r.MaxEnergy);
            }).ToArray(),
            Hand = p1Hand.Select((id, i) => new CardInstance(i + 1, MaybeKnown<int>.Known(id))).ToArray(),
            Deck = Enumerable.Repeat(332004, 15).Select((id, i) => new CardInstance(50 + i, MaybeKnown<int>.Known(id))).ToArray(),
            Dice = p1Dice.Select((t, i) => new DieInstance(100 + i, t)).ToArray(),
            InitialDeckActionCardIds = p1InitialDeck ?? Enumerable.Repeat(332004, 30).ToArray(),
            CanChargedThisAction = p1Dice.Length % 2 == 0
        };
        var p2 = baseState.P2 with
        {
            ActiveCharacterIndex = 0,
            Characters = p2Roles.Select((id, slot) =>
            {
                var r = registry.GetRoleDefinition(id)!;
                return CharacterState.CreateInitial(slot, id, r.MaxHp, r.MaxEnergy);
            }).ToArray(),
            Hand = [],
            Deck = Enumerable.Repeat(332004, 15).Select((id, i) => new CardInstance(80 + i, MaybeKnown<int>.Known(id))).ToArray(),
            Dice = [],
            InitialDeckActionCardIds = Enumerable.Repeat(332004, 30).ToArray()
        };

        return new MatchEngine(
            baseState with { Round = 1, Phase = GamePhase.ActionPhase, ActivePlayer = PlayerId.P1, P1 = p1, P2 = p2 },
            ruleProvider: registry
        );
    }

    [Fact]
    public void Furina_TransformsWithSeatsSacredAndSecular_AndTransformsSummonInPlace()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1211, 1614, 1612],
            [1104, 1408, 2306],
            [MvpCurrentPack.SeatsSacredAndSecularCardId],
            [DiceType.Hydro, DiceType.Hydro, DiceType.Hydro],
            registry
        );

        // Furina Ousia (1211) ES summons Salon Members (Usage 2)
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        Assert.Contains(engine.State.P1.Summons, s => s.SummonKey == MvpCurrentPack.SalonMembersSummon && s.Counter?.Value == 2);

        // P2 ends round
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);

        // Seats Sacred and Secular (0-cost, Fast Action) transforms 1211 -> 1212 and Salon Members -> Singer of Many Waters (keeps Usage 2!)
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.Equal(1212, engine.State.P1.Characters[0].CardId);
        Assert.Contains(engine.State.P1.Summons, s => s.SummonKey == MvpCurrentPack.SingerOfManyWatersSummon && s.Counter?.Value == 2);
        Assert.Equal(PlayerId.P1, engine.State.ActivePlayer);
    }

    [Fact]
    public void Furina_SalonMembers_DealsHydroPlusSelfPiercingPlusHydro_WhenAllyHpAtLeastSix()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1211, 1614, 1612],
            [1104, 1408, 2306],
            [],
            [DiceType.Hydro, DiceType.Hydro, DiceType.Hydro],
            registry
        );
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);

        // Remove Linnea passive SummonDmgIncreaseStatus to verify raw Salon Members damage (1 + 1 = 2 Hydro)
        var st = engine.State.WithPlayer(engine.State.P1 with
        {
            TeamStatuses = engine.State.P1.TeamStatuses.Where(s => s.StatusKey != MvpCurrentPack.SummonDmgIncreaseStatus).ToArray()
        });
        engine = new MatchEngine(st, ruleProvider: registry);
        var p2HpBefore = engine.State.P2.Characters[0].Hp;
        var p1HpBefore = engine.State.P1.Characters[0].Hp;

        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);

        Assert.Equal(p2HpBefore - 2, engine.State.P2.Characters[0].Hp);
        Assert.Equal(p1HpBefore - 1, engine.State.P1.Characters[0].Hp);
    }

    [Fact]
    public void Furina_UniversalRevelry_StacksRevelryOnHealAndBoostsDamage()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1211, 1614, 1612],
            [1104, 1408, 2306],
            [MvpCurrentPack.UnderseaTreasureCardId],
            [DiceType.Hydro, DiceType.Hydro, DiceType.Hydro, DiceType.Hydro],
            registry
        );

        // Give Furina 2 Energy and injure her to 8 HP so healing fires OnCharacterHealed
        var chars = engine.State.P1.Characters.ToList();
        chars[0] = chars[0] with { Energy = 2, Hp = 8 };
        engine = new MatchEngine(engine.State.WithPlayer(engine.State.P1 with { Characters = chars }), ruleProvider: registry);

        // Burst: Let the People Rejoice (4 Hydro, 2 Energy) -> 2 Hydro DMG + Universal Revelry
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 2, [100, 101, 102, 103])).Succeeded);
        Assert.Contains(engine.State.P1.TeamStatuses, s => s.StatusKey == MvpCurrentPack.UniversalRevelryStatus);

        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);

        // Undersea Treasure heals active Furina 1 HP -> Universal Revelry adds +1 Revelry stack!
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.Contains(engine.State.P1.TeamStatuses, s => s.StatusKey == MvpCurrentPack.RevelryStatus && s.Counter?.Value == 1);
    }

    [Fact]
    public void ScionsOfTheCanopy_GeneratesDieAndIncrementsPoint_ForNonInitialDeckCard()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1614, 1211, 1612],
            [1104, 1408, 2306],
            [321024, MvpCurrentPack.FriendlyCompanionCardId, MvpCurrentPack.SeatsSacredAndSecularCardId],
            [DiceType.Geo, DiceType.Geo],
            registry,
            p1InitialDeck: Enumerable.Repeat(332004, 30).ToArray()
        );

        // Play Scions of the Canopy (cost 0, point = 1)
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        var scions = engine.State.P1.Supports.First(s => s.SupportKey == MvpCurrentPack.ScionsOfTheCanopySupport);
        Assert.Equal(1, scions.Counter?.Value);

        // Play Seats Sacred and Secular (generated, original cost 0 < point 1) -> does NOT trigger Scions
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 3, [])).Succeeded);
        Assert.Equal(1, engine.State.P1.Supports.First(s => s.SupportKey == MvpCurrentPack.ScionsOfTheCanopySupport).Counter?.Value);
        Assert.Equal(2, engine.State.P1.Dice.Count);

        // Play Friendly Companion (generated, original cost 1 >= point 1) -> spends 1 Geo, generates 1 basic die, point -> 2!
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 2, [100])).Succeeded);
        Assert.Equal(2, engine.State.P1.Supports.First(s => s.SupportKey == MvpCurrentPack.ScionsOfTheCanopySupport).Counter?.Value);
        Assert.Equal(2, engine.State.P1.Dice.Count); // 2 - 1 spent + 1 generated
    }

    [Fact]
    public void UserFurinaDeck_AllCardsResolveCleanlyInRegistry()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        int[] roles = [1614, 1211, 1612];
        int[] actions =
        [
            216141, 312017, 312025, 321024, 330012, 331721, 332004, 332019, 332024, 332025,
            332032, 332052, 332054, 332055, 332060, 332062, 332064, 333027
        ];

        foreach (var rid in roles)
        {
            Assert.NotNull(registry.GetRoleDefinition(rid));
        }

        foreach (var aid in actions)
        {
            Assert.NotNull(registry.GetActionDefinition(aid));
            Assert.NotNull(registry.GetActionCard(aid));
        }
    }

    [Fact]
    public void FurinaTalent_CenterOfAttention_HealsStandbyInOusia_AndBoostsPlusSelfPiercingInPneuma()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1211, 1614, 1612],
            [1104, 1408, 2306],
            [212111, MvpCurrentPack.SeatsSacredAndSecularCardId],
            [DiceType.Hydro, DiceType.Hydro, DiceType.Hydro, DiceType.Hydro, DiceType.Hydro, DiceType.Hydro],
            registry
        );

        // Injure standby slot 1 to 6 HP so Ousia Center of Attention heal is observable
        var chars = engine.State.P1.Characters.ToList();
        chars[1] = chars[1] with { Hp = 6 };
        engine = new MatchEngine(engine.State.WithPlayer(engine.State.P1 with { Characters = chars }), ruleProvider: registry);

        // Play Furina Talent (3 Hydro) -> summons Salon Members + attaches Center of Attention
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        Assert.Equal(212111, engine.State.P1.Characters[0].TalentCardId);
        Assert.Contains(engine.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.CenterOfAttentionStatus);

        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);

        // Ousia (1211) NA -> converts to Hydro, heals standby slot 1 (6 -> 7) and slot 2 (stays max), consumes Center of Attention
        var oppHpBefore = engine.State.P2.Characters[0].Hp;
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 0, [103, 104, 105])).Succeeded);
        Assert.Equal(oppHpBefore - 2, engine.State.P2.Characters[0].Hp);
        Assert.Contains(ElementType.Hydro, engine.State.P2.Characters[0].AppliedElements);
        Assert.Equal(7, engine.State.P1.Characters[1].Hp);
        Assert.DoesNotContain(engine.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.CenterOfAttentionStatus);

        // Switch to Pneuma (1212), cast ES (re-applies Center of Attention), then NA -> +2 DMG (4 Hydro) + 1 self Piercing!
        var st2 = engine.State
            .WithPlayer(engine.State.P1 with { Dice = [new DieInstance(200, DiceType.Hydro), new DieInstance(201, DiceType.Hydro), new DieInstance(202, DiceType.Hydro), new DieInstance(203, DiceType.Hydro), new DieInstance(204, DiceType.Hydro), new DieInstance(205, DiceType.Hydro)] }) with
        {
            ActivePlayer = PlayerId.P1
        };
        engine = new MatchEngine(st2, ruleProvider: registry);
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 2, [])).Succeeded);
        Assert.Equal(1212, engine.State.P1.Characters[0].CardId);
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [200, 201, 202])).Succeeded);
        Assert.Contains(engine.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.CenterOfAttentionStatus);

        var p2Hp2 = engine.State.P2.Characters[0].Hp;
        var p1Hp2 = engine.State.P1.Characters[0].Hp;
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 0, [203, 204, 205])).Succeeded);
        Assert.Equal(p2Hp2 - 4, engine.State.P2.Characters[0].Hp);
        Assert.Equal(p1Hp2 - 1, engine.State.P1.Characters[0].Hp);
    }
}
