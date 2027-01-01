using GitcgEngine.Cards;
using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class MvpFullRulesTests
{
    private static MatchEngine CreateEngine(
        int[] p1Roles,
        int[] p2Roles,
        int[] p1Hand,
        DiceType[] p1Dice,
        CardDefinitionRegistry registry,
        int[]? p1Deck = null,
        DiceType[]? p2Dice = null,
        int[]? p2Hand = null,
        RngMode mode = RngMode.External
    )
    {
        var baseState = GameState.Empty(MvpCurrentPack.Version, mode);
        var p1 = baseState.P1 with
        {
            ActiveCharacterIndex = 0,
            Characters = p1Roles.Select((id, slot) =>
            {
                var r = registry.GetRoleDefinition(id)!;
                return CharacterState.CreateInitial(slot, id, r.MaxHp, r.MaxEnergy) with
                {
                    FightingSpirit = id == 1315 ? 0 : null
                };
            }).ToArray(),
            Hand = p1Hand.Select((id, i) => new CardInstance(i + 1, MaybeKnown<int>.Known(id))).ToArray(),
            Deck = (p1Deck ?? Enumerable.Repeat(332004, 15).ToArray()).Select((id, i) => new CardInstance(50 + i, MaybeKnown<int>.Known(id))).ToArray(),
            Dice = p1Dice.Select((t, i) => new DieInstance(100 + i, t)).ToArray(),
            InitialDeckActionCardIds = p1Deck ?? Enumerable.Repeat(332004, 30).ToArray(),
            InitialTalentCount = (p1Deck ?? []).Count(registry.IsTalentCard)
        };
        var p2 = baseState.P2 with
        {
            ActiveCharacterIndex = 0,
            Characters = p2Roles.Select((id, slot) =>
            {
                var r = registry.GetRoleDefinition(id)!;
                return CharacterState.CreateInitial(slot, id, r.MaxHp, r.MaxEnergy);
            }).ToArray(),
            Hand = (p2Hand ?? []).Select((id, i) => new CardInstance(200 + i, MaybeKnown<int>.Known(id))).ToArray(),
            Deck = Enumerable.Range(0, 15).Select(i => new CardInstance(250 + i, MaybeKnown<int>.Known(332004))).ToArray(),
            Dice = (p2Dice ?? [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Omni]).Select((t, i) => new DieInstance(300 + i, t)).ToArray()
        };

        var engine = new MatchEngine(
            baseState with { Round = 1, Phase = GamePhase.ActionPhase, ActivePlayer = PlayerId.P1, P1 = p1, P2 = p2, NextInstanceId = 500 },
            ruleProvider: registry
        );

        var startCtx = new RuleExecutionContext
        {
            State = engine.State, Player = PlayerId.P1, CommandSeq = 0, EmittedEvents = [],
            Combat = engine.Combat, Triggers = engine.Triggers, RuleProvider = registry
        };
        registry.OnMatchStarted(startCtx);
        return engine;
    }

    [Fact]
    public void FishAndChips_ReducesSkillCostByOneForEveryAllyOnce_AndDryRunMatches()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1104, 1402, 2602],
            [1310, 1408, 2306],
            [333013], // Fish and Chips (2 unaligned)
            [DiceType.Hydro, DiceType.Geo, DiceType.Cryo, DiceType.Cryo, DiceType.Omni],
            registry
        );

        Assert.Equal(3, engine.GetEffectiveSkillCost(PlayerId.P1, 1)!.TotalDice);
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);

        // ALL 3 allies gained fish_and_chips and Fullness
        Assert.All(engine.State.P1.Characters, ch =>
        {
            Assert.True(ch.IsFullThisRound);
            Assert.Contains(ch.EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.FishAndChipsStatus);
        });

        // Effective skill cost for Chongyun ES is now 2 Cryo (dry-run MUST NOT consume status)
        var preview = engine.GetEffectiveSkillCost(PlayerId.P1, 1)!;
        Assert.Equal(2, preview.TotalDice);
        Assert.Contains(engine.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.FishAndChipsStatus);

        // Spending 2 dice on skill 1 SUCCEEDS and consumes ONLY Chongyun's charge
        var res = engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [102, 103]));
        Assert.True(res.Succeeded);
        Assert.DoesNotContain(engine.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.FishAndChipsStatus);
        Assert.Contains(engine.State.P1.Characters[1].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.FishAndChipsStatus);
        Assert.Contains(engine.State.P1.Characters[2].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.FishAndChipsStatus);
    }

    [Fact]
    public void FoodCards_NorthernChicken_SingYourHeartOut_And_LakkaberryPie_MatchOfficialWording()
    {
        var registry = MvpCurrentPack.CreateRegistry();

        // Northern Smoked Chicken: NA costs -1 Unaligned only
        var e1 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [333004], [DiceType.Cryo, DiceType.Geo], registry);
        Assert.True(e1.Apply(new PlayCardCommand(PlayerId.P1, 1, [], TargetRefs: [0])).Succeeded);
        var naCost = e1.GetEffectiveSkillCost(PlayerId.P1, 0)!;
        Assert.Equal(1, naCost.MatchingElement);
        Assert.Equal(1, naCost.Unaligned);
        Assert.Equal(3, e1.GetEffectiveSkillCost(PlayerId.P1, 1)!.TotalDice); // ES untouched
        Assert.True(e1.Apply(new UseSkillCommand(PlayerId.P1, 0, [100, 101])).Succeeded);

        // Sing Your Heart Out: Draw 2, ALL allies Satiated, next 2 switches cost -1
        var e2 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [333027], [DiceType.Cryo, DiceType.Geo, DiceType.Hydro], registry);
        Assert.True(e2.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        Assert.Equal(2, e2.State.P1.Hand.Count);
        Assert.All(e2.State.P1.Characters, c => Assert.True(c.IsFullThisRound));
        Assert.Equal(0, e2.GetEffectiveSwitchCost(PlayerId.P1, 1).TotalDice);
        Assert.True(e2.Apply(new SwitchCharacterCommand(PlayerId.P1, 1, [])).Succeeded);

        // Lakkaberry Pie: next 2 skills on target cost -2 dice
        var e3 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [333031], [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo], registry);
        Assert.True(e3.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101, 102, 103], TargetRefs: [0])).Succeeded);
        Assert.Equal(1, e3.GetEffectiveSkillCost(PlayerId.P1, 1)!.TotalDice);
        Assert.True(e3.Apply(new UseSkillCommand(PlayerId.P1, 1, [104])).Succeeded);
        Assert.Contains(e3.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.LakkaberryPieStatus && s.Counter?.Value == 1);
    }

    [Fact]
    public void Chongyun_FrostField_ConvertsClaymorePhysicalToCryo()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1104, 1402, 2602], [1310, 1408, 2306], [],
            [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Geo, DiceType.Geo], registry
        );

        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded); // P1 stays active

        // Next Chongyun NA (Physical) converts to Cryo DMG!
        var na = engine.Apply(new UseSkillCommand(PlayerId.P1, 0, [103, 104, 105]));
        Assert.True(na.Succeeded);
        Assert.Contains(na.EmittedEvents, e => e is DamageCalculatedEvent d && d.Element == ElementType.Cryo && d.FinalDamage == 2);
    }

    [Fact]
    public void Lyney_PropSurplus_BuffsBewilderingLightsAndHeals_AndHatFiresEndPhase()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1310, 1408, 2306], [1104, 1402, 2602], [],
            [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro], registry
        );

        // Prop Arrow (skill 3): 2 Pyro, Hat summon, +1 Prop Surplus, self 1 Piercing (HP 10->9)
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 3, [100, 101, 102])).Succeeded);
        Assert.Equal(9, engine.State.P1.Characters[0].Hp);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);

        // Bewildering Lights (skill 1): 3+1=4 Pyro DMG, consumes Prop Surplus, heals 1 (HP 9->10)
        var es = engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [103, 104, 105]));
        Assert.True(es.Succeeded);
        Assert.Equal(10, engine.State.P1.Characters[0].Hp);
        Assert.Contains(es.EmittedEvents, e => e is DamageCalculatedEvent d && d.FinalDamage == 4);
        Assert.DoesNotContain(engine.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.PropSurplusStatus);

        // End Round -> Grin-Malkin Hat fires 1 Pyro DMG at Chongyun
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        Assert.Equal(4, engine.State.P2.Characters[0].Hp); // 11 - 2 - 4 - 1 = 4
    }

    [Fact]
    public void Razor_TheWolfWithin_And_SurgeOfLightning_DealFollowUpElectro()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1402, 1104, 2602], [1310, 1408, 2306], [214022],
            [DiceType.Electro, DiceType.Electro, DiceType.Electro, DiceType.Electro, DiceType.Electro], registry
        );

        // Equip Surge of Lightning (2 Electro) -> attaches The Wolf Within (Duration 1)
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.Equal(214022, engine.State.P1.Characters[0].TalentCardId);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);

        // Razor ES (3 Electro) -> triggers The Wolf Within (2+1 = 3 Electro!)
        var es = engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [102, 103, 104]));
        Assert.True(es.Succeeded);
        Assert.Equal(4, engine.State.P2.Characters[0].Hp); // 10 - 3 - 3 = 4
    }

    [Fact]
    public void YaeMiko_SesshouSakuraEarlyEnd_And_TenkoThunderbolts_Work()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1408, 1310, 2306], [1104, 1402, 2602], [],
            [DiceType.Electro, DiceType.Electro, DiceType.Electro, DiceType.Electro, DiceType.Electro, DiceType.Electro], registry
        );

        // Two ES -> Sesshou Sakura with 6 usages
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [103, 104, 105])).Succeeded);
        Assert.Equal(6, engine.State.P1.Summons.First(s => s.SummonKey == MvpCurrentPack.SesshouSakuraSummon).Counter!.Value);

        // Declare End Round with >=4 usages -> deals 2 Electro (ramped atk) immediately AND 2 in End Phase!
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        Assert.Equal(7, engine.State.P2.Characters[0].Hp); // 11 - 2 (declare) - 2 (end phase) = 7
    }

    [Fact]
    public void Sethos_BlackKitesEnigma_ConsumesEnergyForPiercing()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1413, 1517, 1217], [1310, 1408, 2306], [],
            [DiceType.Electro, DiceType.Pyro, DiceType.Hydro], registry
        );
        // Give Sethos 2 Energy manually for test
        var c0 = engine.State.P1.Characters[0] with { Energy = 2 };
        var st = engine.State.WithPlayer(engine.State.P1 with { Characters = [c0, engine.State.P1.Characters[1], engine.State.P1.Characters[2]] });
        var e2 = new MatchEngine(st, ruleProvider: registry);

        var na = e2.Apply(new UseSkillCommand(PlayerId.P1, 0, [100, 101, 102]));
        Assert.True(na.Succeeded);
        Assert.Equal(0, e2.State.P1.Characters[0].Energy); // NA gained 0 & consumed 2
        // Lyney took 2 Phys + (2+1)=3 Piercing = 5 DMG!
        Assert.Equal(5, e2.State.P2.Characters[0].Hp);
    }

    [Fact]
    public void Columbina_LunarCharged_CreatesThundercloudAndElectricShock()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1217, 1413, 1517], [1310, 1408, 2306], [],
            [DiceType.Hydro, DiceType.Hydro, DiceType.Hydro], registry,
            p2Hand: [332004, 332001]
        );
        // Pre-apply Electro aura to opponent active
        var oppC0 = engine.State.P2.Characters[0] with { AppliedElements = [ElementType.Electro] };
        var st = engine.State.WithPlayer(engine.State.P2 with { Characters = [oppC0, engine.State.P2.Characters[1], engine.State.P2.Characters[2]] });
        var e2 = new MatchEngine(st, ruleProvider: registry);

        // Columbina ES (1 Hydro) triggers Electro-Charged -> Lunar-Charged!
        var res = e2.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102]));
        Assert.True(res.Succeeded);
        Assert.Contains(e2.State.P1.Summons, s => s.SummonKey == MvpCurrentPack.ThundercloudSummon);
        Assert.Contains(e2.State.P2.Hand, c => c.ElectricShockStacks > 0);
    }

    [Fact]
    public void Illuga_Passive_And_Linnea_LumiUpgrade_Work()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var e = CreateEngine([1612, 1614, 1315], [1310, 1408, 2306], [], [DiceType.Geo, DiceType.Geo, DiceType.Geo, DiceType.Geo, DiceType.Geo, DiceType.Geo], registry);

        // Illuga ES adds Aedon to hand; Unwithering in Winter attaches Cost Reduction=1!
        Assert.True(e.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        var aedon = e.State.P1.Hand.FirstOrDefault(c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.AedonCardId);
        Assert.NotNull(aedon);
        Assert.Equal(1, aedon!.CostReduction);

        // Linnea ES (2 Geo) twice upgrades Lumi Impressive Strike -> Super-duper Impressive Strike
        var el = CreateEngine([1614, 1612, 1315], [1310, 1408, 2306], [], [DiceType.Geo, DiceType.Geo, DiceType.Geo, DiceType.Geo, DiceType.Geo, DiceType.Geo], registry);
        Assert.True(el.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.Contains(el.State.P1.Hand, c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.LumiImpressiveStrikeCardId);
        Assert.True(el.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        Assert.True(el.Apply(new UseSkillCommand(PlayerId.P1, 1, [102, 103])).Succeeded);
        Assert.Contains(el.State.P1.Hand, c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.LumiSuperDuperStrikeCardId);
    }

    [Fact]
    public void Azhdaha_AbsorbsElementAndUnlocksSkill3_And_GoldflameFlyingSwirlReducesDmg()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine([2602, 1104, 1402], [2306, 1310, 1408], [], [DiceType.Geo, DiceType.Geo, DiceType.Geo], registry);
        var oppC0 = engine.State.P2.Characters[0] with { AppliedElements = [ElementType.Pyro] };
        var st = engine.State.WithPlayer(engine.State.P2 with { Characters = [oppC0, engine.State.P2.Characters[1], engine.State.P2.Characters[2]] });
        var e2 = new MatchEngine(st, ruleProvider: registry);

        Assert.True(e2.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        Assert.Equal(ElementType.Pyro, e2.State.P1.Characters[0].AbsorbedElement);
        Assert.Contains(e2.State.P1.Dice, d => d.Type == DiceType.Pyro);

        // Goldflame Rising Scorchwind attaches 2 Flying Swirl stacks
        var eg = CreateEngine([2306, 1310, 1408], [1104, 1402, 2602], [], [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro], registry);
        Assert.True(eg.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        Assert.Equal(2, eg.State.P1.Characters[0].EffectiveStatuses.First(s => s.StatusKey == MvpCurrentPack.FlyingSwirlStatus).Counter!.Value);
        var events = new List<MatchEvent>();
        var afterHit = eg.Combat.DealDamage(eg.State, new DamageRequest(PlayerId.P2, PlayerId.P1, 0, ElementType.Cryo, 3), eg.Triggers, 2, null, events);
        Assert.Equal(9, afterHit.P1.Characters[0].Hp); // 11 - (3 - 1) = 9
    }

    [Fact]
    public void Supports_Artifacts_Events_And_Techniques_ExecuteFaithfully()
    {
        var registry = MvpCurrentPack.CreateRegistry();

        // Stormterror's Lair (321015) draws a Talent & discounts Talent card by 1
        var e1 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [321015], [DiceType.Cryo, DiceType.Cryo, DiceType.Electro], registry, p1Deck: [214022, 332004]);
        Assert.True(e1.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        var drawnTalent = e1.State.P1.Hand.First(c => c.CardId.TryGetValue(out var cid) && cid == 214022);
        Assert.Equal(1, e1.GetEffectiveCardCost(PlayerId.P1, drawnTalent.InstanceId)!.TotalDice);

        // Chinju Forest (321012) reduces NA unaligned cost by 1 when dice count is even
        var e2 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [321012], [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Geo], registry);
        Assert.True(e2.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.Equal(2, e2.State.P1.Dice.Count); // even!
        Assert.Equal(2, e2.GetEffectiveSkillCost(PlayerId.P1, 0)!.TotalDice);

        // Xenochromatic Hunter's Ray (313001) + UseTechniqueCommand (cost 2 Void, 2 Phys DMG)
        var e3 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [313001], [DiceType.Cryo, DiceType.Geo], registry);
        Assert.True(e3.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.Equal(313001, e3.State.P1.Characters[0].TechniqueCardId);
        Assert.True(e3.Apply(new UseTechniqueCommand(PlayerId.P1, [100, 101])).Succeeded);
        Assert.Equal(8, e3.State.P2.Characters[0].Hp);
        Assert.Equal(1, e3.State.P1.Characters[0].TechniqueUsages);

        // Flowing Rings (312019) draws 1 card after NA
        var e4 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [312019], [DiceType.Cryo, DiceType.Geo, DiceType.Hydro], registry);
        Assert.True(e4.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.True(e4.Apply(new UseSkillCommand(PlayerId.P1, 0, [100, 101, 102])).Succeeded);
        Assert.Single(e4.State.P1.Hand);

        // Lyresong (332024) returns artifact to hand & discounts next artifact by 2 when played first
        var e5 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332024], [DiceType.Cryo], registry);
        var p1Art = e5.State.P1.Characters[0] with { ArtifactCardId = 312004 };
        var e5b = new MatchEngine(e5.State.WithPlayer(e5.State.P1 with { Characters = [p1Art, e5.State.P1.Characters[1], e5.State.P1.Characters[2]] }), ruleProvider: registry);
        Assert.True(e5b.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.Null(e5b.State.P1.Characters[0].ArtifactCardId);
        var returnedArt = e5b.State.P1.Hand.First(c => c.CardId.TryGetValue(out var cid) && cid == 312004);
        Assert.Equal(0, e5b.GetEffectiveCardCost(PlayerId.P1, returnedArt.InstanceId)!.TotalDice);

        // Narration Footnotes (332052) summons Toy Guard on both sides
        var e6 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332052], [], registry);
        Assert.True(e6.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.Contains(e6.State.P1.Summons, s => s.SummonKey == MvpCurrentPack.ToyGuardSummon);
        Assert.Contains(e6.State.P2.Summons, s => s.SummonKey == MvpCurrentPack.ToyGuardSummon);

        // Fell Dragon's Awakening (332051) summons Fell Dragon
        var e7 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332051], [DiceType.Cryo, DiceType.Cryo], registry);
        Assert.True(e7.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.Contains(e7.State.P1.Summons, s => s.SummonKey == MvpCurrentPack.FellDragonSummon);

        // Streaming Song (330015) converts 3 dice to Omni & stays active
        var e8 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [330015], [DiceType.Cryo, DiceType.Cryo, DiceType.Geo, DiceType.Hydro, DiceType.Pyro], registry);
        Assert.True(e8.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.Equal(3, e8.State.P1.Dice.Count(d => d.Type == DiceType.Omni));
    }

    [Fact]
    public void Varka_SturmUndDrang_And_Infusion_Work()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1517, 1413, 1217], [1310, 1408, 2306], [],
            [DiceType.Anemo, DiceType.Anemo, DiceType.Anemo, DiceType.Anemo, DiceType.Geo, DiceType.Geo, DiceType.Anemo, DiceType.Geo, DiceType.Geo], registry
        );

        // Windbound Execution -> 1 Anemo DMG + Hydro infusion (priority Pyro>Hydro>Electro>Cryo: team has Hydro & Electro)
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        Assert.Equal(ElementType.Hydro, engine.State.P1.Characters[0].InfusedElement);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);

        // NA #1 -> converts to Hydro + deals 1 Anemo follow-up
        var na1 = engine.Apply(new UseSkillCommand(PlayerId.P1, 0, [103, 104, 105]));
        Assert.True(na1.Succeeded);
        Assert.Contains(na1.EmittedEvents, ev => ev is DamageCalculatedEvent d && d.Element == ElementType.Hydro);
        Assert.Contains(na1.EmittedEvents, ev => ev is DamageCalculatedEvent d && d.Element == ElementType.Anemo && d.BaseDamage == 1);

        // NA #2 -> prompts Windbound Execution choice!
        var na2 = engine.Apply(new UseSkillCommand(PlayerId.P1, 0, [106, 107, 108]));
        Assert.True(na2.Succeeded);
        Assert.NotNull(engine.State.PendingChoice);
        Assert.Equal("varka_windbound_choice", engine.State.PendingChoice!.PromptKey);
        Assert.True(engine.Apply(new SubmitChoiceCommand(PlayerId.P1, engine.State.PendingChoice.ChoiceId, [1])).Succeeded);
        Assert.Null(engine.State.PendingChoice);
    }

    [Fact]
    public void RemainingMvpActions_Talents_Artifacts_Supports_Arcane_And_Events_AllVerified()
    {
        var registry = MvpCurrentPack.CreateRegistry();

        // Mavuika: Fighting Spirit on ally NA, Burst (4 Pyro + >=3 FS) consumes all & attaches Crucible at 6 FS, Talent (213151)
        var em = CreateEngine([1315, 1104, 2602], [1310, 1408, 2306], [213151], [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro], registry);
        Assert.True(em.Apply(new PlayCardCommand(PlayerId.P1, 1, [100])).Succeeded);
        Assert.NotNull(em.State.PendingChoice);
        Assert.True(em.Apply(new SubmitChoiceCommand(PlayerId.P1, em.State.PendingChoice!.ChoiceId, [2])).Succeeded); // Soaring Ascent
        Assert.Contains(em.State.P1.Hand, c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.FlamestriderSoaringAscentCardId);
        var m0 = em.State.P1.Characters[0] with { FightingSpirit = 6 };
        var emb = new MatchEngine(em.State.WithPlayer(em.State.P1 with { Characters = [m0, em.State.P1.Characters[1], em.State.P1.Characters[2]] }), ruleProvider: registry);
        Assert.True(emb.Apply(new UseSkillCommand(PlayerId.P1, 2, [101, 102, 103, 104])).Succeeded);
        Assert.Contains(emb.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.CrucibleOfDeathAndLifeStatus);
        Assert.Equal(4, emb.State.P2.Characters[0].Hp); // 10 - 6

        // Lost Legacies in the Sand (330012): Sanctify the Defiled puts hand on bottom & draws hand+1
        var ell = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [330012, 332004], [], registry);
        Assert.True(ell.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.True(ell.Apply(new SubmitChoiceCommand(PlayerId.P1, ell.State.PendingChoice!.ChoiceId, [2])).Succeeded);
        Assert.Equal(2, ell.State.P1.Hand.Count); // 1 returned + 1 extra

        // The Other Side of the Frostmoon (330013) + Moonsign: Ascendant Gleam (331721) + Cleaning Time (332062)
        var efr = CreateEngine([1217, 1612, 1614], [1310, 1408, 2306], [330013, 331721, 332004, 332062], [], registry);
        Assert.True(efr.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.True(efr.Apply(new PlayCardCommand(PlayerId.P1, 2, [])).Succeeded);
        Assert.Contains(efr.State.P1.Hand, c => c.CostReduction > 0);
        Assert.True(efr.State.P1.Deck[0].CostReduction > 0);
        Assert.True(efr.Apply(new PlayCardCommand(PlayerId.P1, 4, [])).Succeeded);
        Assert.NotEmpty(efr.State.P1.Dice);

        // Shadow of the Sand King (312017), Heart of Khvarena (312021), Golden Troupe (312025), Gladiator's Triumphus (312029), Conductor's Top Hat (312030)
        var eart = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [312017, 312021, 312025, 312029, 312030], [DiceType.Cryo, DiceType.Cryo, DiceType.Hydro, DiceType.Geo], registry);
        Assert.True(eart.Apply(new PlayCardCommand(PlayerId.P1, 1, [100])).Succeeded); // Shadow draws 1
        Assert.Equal(5, eart.State.P1.Hand.Count);
        Assert.True(eart.Apply(new PlayCardCommand(PlayerId.P1, 3, [], TargetRefs: [1])).Succeeded); // Golden Troupe on C1
        Assert.True(eart.Apply(new PlayCardCommand(PlayerId.P1, 5, [101], TargetRefs: [2])).Succeeded); // Conductor on C2
        Assert.True(eart.Apply(new SwitchCharacterCommand(PlayerId.P1, 2, [102])).Succeeded); // Triggers Conductor: discards highest, 2 Omni, -1 discount!
        Assert.Contains(eart.State.P1.TeamStatuses, s => s.StatusKey == MvpCurrentPack.ConductorsDiscountStatus);

        // Chang the Ninth (322009), Treasure-Seeking Seelie (323004), Zeitlind (322035), Awesome Bro (332050), Power of Research (332064)
        var esup = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [322009, 323004, 322035, 332050, 332064, 332019], [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo], registry, p1Deck: [313001, 332004]);
        Assert.True(esup.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded); // Chang
        Assert.True(esup.Apply(new PlayCardCommand(PlayerId.P1, 2, [100])).Succeeded); // Seelie
        Assert.True(esup.Apply(new PlayCardCommand(PlayerId.P1, 3, [101])).Succeeded); // Zeitlind
        Assert.True(esup.Apply(new PlayCardCommand(PlayerId.P1, 4, [102])).Succeeded); // Awesome Bro draws 313001
        Assert.True(esup.Apply(new PlayCardCommand(PlayerId.P1, 5, [103])).Succeeded); // Power of Research
        var diceBefore = esup.State.P1.Dice.Count;
        Assert.True(esup.Apply(new PlayCardCommand(PlayerId.P1, 6, [104, 105, 106])).Succeeded); // Legend of Vennessa (cost 3) -> +4 + 1 = +5 dice!
        Assert.Equal(diceBefore - 3 + 5, esup.State.P1.Dice.Count);

        // Boar Princess (332025), Underwater Treasure Hunt (332031), Countdown to the Show: 3 (332032), Lose Money (332036), Blessing from M (332054), Revelrous Beats (332055), Genius Upgrade (332060), Witch's Homework (332065), To the Moon (332067)
        var eev = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332025, 332031, 332032, 332036, 332055, 332060, 332065, 332067],
            [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo],
            registry, p1Deck: [214022, 215171, 216141, 321012, 332004, 332004, 332004, 332004]);
        Assert.True(eev.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded); // Boar Princess
        Assert.True(eev.Apply(new PlayCardCommand(PlayerId.P1, 2, [100, 101])).Succeeded); // Underwater Treasure Hunt
        Assert.Equal(6, eev.State.P1.Deck.Count(c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.UnderseaTreasureCardId));
        Assert.True(eev.Apply(new PlayCardCommand(PlayerId.P1, 4, [])).Succeeded); // Lose Money
        Assert.True(eev.Apply(new PlayCardCommand(PlayerId.P1, 6, [])).Succeeded); // Genius Upgrade -> generates Seelie + Empowers 2 cards
        Assert.Contains(eev.State.P1.Hand, c => c.HasEmpowerment);
        Assert.True(eev.Apply(new PlayCardCommand(PlayerId.P1, 7, [102])).Succeeded); // Witch's Homework -> draws Talent + Cost Reduction
        Assert.Contains(eev.State.P1.Hand, c => c.CostReduction > 0);
        Assert.True(eev.Apply(new PlayCardCommand(PlayerId.P1, 8, [103])).Succeeded); // To the Moon -> draws Location

        // Lava Blessing (331007) -> Pyro Crystallize -> choice Turnfire/Remelting
        var elava = CreateEngine([2602, 1310, 1104], [1402, 1408, 2306], [331007], [DiceType.Geo, DiceType.Geo, DiceType.Geo, DiceType.Geo, DiceType.Geo], registry);
        var oppPyro = elava.State.P2.Characters[0] with { AppliedElements = [ElementType.Pyro] };
        var elava2 = new MatchEngine(elava.State.WithPlayer(elava.State.P2 with { Characters = [oppPyro, elava.State.P2.Characters[1], elava.State.P2.Characters[2]] }), ruleProvider: registry);
        Assert.True(elava2.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.True(elava2.Apply(new UseSkillCommand(PlayerId.P1, 1, [102, 103, 104])).Succeeded);
        Assert.NotNull(elava2.State.PendingChoice);
        Assert.Equal("lava_blessing_choice", elava2.State.PendingChoice!.PromptKey);
        Assert.True(elava2.Apply(new SubmitChoiceCommand(PlayerId.P1, elava2.State.PendingChoice.ChoiceId, [1])).Succeeded);
        Assert.Contains(elava2.State.P1.Hand, c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.LavaBlessingTurnfireCardId);

        // Overload Blessing (331012) -> Overloaded -> choice Pursuing Fire/Thunderstrike
        var eov = CreateEngine([1310, 1402, 1408], [1104, 2602, 2306], [331012], [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro], registry);
        var oppElectro = eov.State.P2.Characters[0] with { AppliedElements = [ElementType.Electro] };
        var eov2 = new MatchEngine(eov.State.WithPlayer(eov.State.P2 with { Characters = [oppElectro, eov.State.P2.Characters[1], eov.State.P2.Characters[2]] }), ruleProvider: registry);
        Assert.True(eov2.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.True(eov2.Apply(new UseSkillCommand(PlayerId.P1, 1, [102, 103, 104])).Succeeded);
        Assert.NotNull(eov2.State.PendingChoice);
        Assert.Equal("overload_blessing_choice", eov2.State.PendingChoice!.PromptKey);
        Assert.True(eov2.Apply(new SubmitChoiceCommand(PlayerId.P1, eov2.State.PendingChoice.ChoiceId, [2])).Succeeded);
        Assert.Contains(eov2.State.P1.Hand, c => c.CardId.TryGetValue(out var cid) && cid == MvpCurrentPack.OverloadedThunderstrikeCardId);

        // Lunar Cycles Unending (226022): attaches Stone Facets: Elemental Crystallization & generates 1 die per distinct ally element
        var eaz = CreateEngine([2602, 1104, 1402], [1310, 1408, 2306], [226022], [DiceType.Geo, DiceType.Geo], registry);
        Assert.True(eaz.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.Equal(3, eaz.State.P1.Dice.Count); // Geo + Cryo + Electro
        Assert.Contains(eaz.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.StoneFacetsCrystallizationStatus);
    }
}
