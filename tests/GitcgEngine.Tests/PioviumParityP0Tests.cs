using GitcgEngine.Cards;
using GitcgEngine.Cards.Handlers;
using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class PioviumParityP0Tests
{
    private static MatchEngine CreateEngine(
        int[] p1Roles,
        int[] p2Roles,
        int[] p1Hand,
        DiceType[] p1Dice,
        CardDefinitionRegistry registry,
        int[]? p1Deck = null,
        DiceType[]? p2Dice = null,
        int[]? p2Hand = null
    )
    {
        var baseState = GameState.Empty(MvpCurrentPack.Version, RngMode.External);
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
            InitialDeckActionCardIds = p1Deck ?? Enumerable.Repeat(332004, 30).ToArray()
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
    public void LoseMoneyMyself_EndPhase_CreatesOmniNotShield()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332036], [], registry);
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);

        // Give P1 an OnEndPhase trigger that generates a die for P2
        engine.Triggers.Register(TriggerHook.OnEndPhase, "test_p2_gen_die", ctx =>
        {
            var exec = new RuleExecutionContext
            {
                State = ctx.State, Player = PlayerId.P2, CommandSeq = ctx.CommandSeq,
                TimestampUtc = ctx.TimestampUtc, EmittedEvents = ctx.EmittedEvents,
                Combat = ctx.Combat!, Triggers = ctx.Triggers!, RuleProvider = registry
            };
            exec.GenerateDice(DiceType.Pyro);
            ctx.State = exec.State;
        }, priority: 10);

        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        var res = engine.Apply(new DeclareEndRoundCommand(PlayerId.P2));
        Assert.True(res.Succeeded);

        // P1 must have received an Omni die during End Phase (NOT Crystallize Shield)
        Assert.Contains(res.EmittedEvents, e => e is DiceRolledEvent dr && dr.PlayerSide == PlayerId.P1 && dr.Dice.Any(d => d.Type == DiceType.Omni));
        Assert.DoesNotContain(res.EmittedEvents, e => e is StatusChangedEvent sc && sc.PlayerSide == PlayerId.P1 && sc.Status.StatusKey == CoreStatusKeys.CrystallizeShield);
    }

    [Fact]
    public void CombatPipeline_ConversionRunsBeforeReaction_ThenOutgoing_ThenFrozenShatter_ThenShield()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [], [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo], registry);
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded); // Frost Field active

        // Apply Pyro aura on P2 active character (Lyney)
        var oppActive = engine.State.P2.Characters[0] with { AppliedElements = [ElementType.Pyro] };
        var st = engine.State.WithPlayer(engine.State.P2 with { Characters = [oppActive, engine.State.P2.Characters[1], engine.State.P2.Characters[2]] });
        var events = new List<MatchEvent>();

        // Physical hit converted to Cryo in modifyDamage0 MUST trigger Melt (+2) against Pyro aura!
        var afterHit = engine.Combat.DealDamage(
            st,
            new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Physical, 2, IsNormalAttack: true),
            engine.Triggers, 2, null, events, ruleProvider: registry
        );

        Assert.Contains(events, e => e is ElementalReactionTriggeredEvent rx && rx.Reaction == ReactionType.Melt && rx.TriggerElement == ElementType.Cryo);
        Assert.Contains(events, e => e is DamageCalculatedEvent d && d.Element == ElementType.Cryo && d.ReactionBonus == 2 && d.FinalDamage == 4);
        Assert.Equal(3, afterHit.P2.Characters[0].Hp); // 10 - 3 (ES) - 4 (converted Melt) = 3
    }

    [Fact]
    public void YaeMiko_SesshouSakura_ResummonIncreasesDmgToTwo()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1408, 1310, 2306], [1104, 1402, 2602], [],
            [DiceType.Electro, DiceType.Electro, DiceType.Electro, DiceType.Electro, DiceType.Electro, DiceType.Electro], registry
        );

        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102])).Succeeded);
        Assert.Equal(1, engine.State.P1.Summons.First(s => s.SummonKey == MvpCurrentPack.SesshouSakuraSummon).EffectValue);

        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [103, 104, 105])).Succeeded);
        var sakura = engine.State.P1.Summons.First(s => s.SummonKey == MvpCurrentPack.SesshouSakuraSummon);
        Assert.Equal(6, sakura.Counter!.Value);
        Assert.Equal(2, sakura.EffectValue);

        // Declare End Round -> early end deals 2 Electro (EffectValue), End Phase deals 2 Electro (EffectValue)!
        var endRes = engine.Apply(new DeclareEndRoundCommand(PlayerId.P1));
        Assert.True(endRes.Succeeded);
        Assert.Contains(endRes.EmittedEvents, e => e is DamageCalculatedEvent d && d.BaseDamage == 2 && d.Element == ElementType.Electro);
        Assert.Equal(7, engine.State.P2.Characters[0].Hp); // 11 - 2 (early end) - 2 (End Phase) = 7
    }

    [Fact]
    public void Mavuika_PioviumSkillCost_And_CrucibleDecrementsOnNormalAttack()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        Assert.Equal(4, registry.GetRoleDefinition(1315)!.Skills[2].Cost.TotalDice);
        Assert.Equal(2, registry.GetRoleDefinition(1413)!.Skills[1].Cost.TotalDice);
        Assert.Equal(2, registry.GetRoleDefinition(1614)!.Skills[1].Cost.TotalDice);

        // Burst requires >= 3 Fighting Spirit
        var e = CreateEngine([1315, 1104, 2602], [1310, 1408, 2306], [], [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro], registry);
        var failBurst = e.Apply(new UseSkillCommand(PlayerId.P1, 2, [100, 101, 102, 103]));
        Assert.False(failBurst.Succeeded);
        Assert.Equal("INSUFFICIENT_FIGHTING_SPIRIT", failBurst.ErrorCode);

        // With 6 Fighting Spirit, Burst deals 6 Pyro and grants Crucible (Usage 2)
        var m0 = e.State.P1.Characters[0] with { FightingSpirit = 6 };
        var e2 = new MatchEngine(e.State.WithPlayer(e.State.P1 with { Characters = [m0, e.State.P1.Characters[1], e.State.P1.Characters[2]] }), ruleProvider: registry);
        Assert.True(e2.Apply(new UseSkillCommand(PlayerId.P1, 2, [100, 101, 102, 103])).Succeeded);
        Assert.Equal(2, e2.State.P1.Characters[0].EffectiveStatuses.First(s => s.StatusKey == MvpCurrentPack.CrucibleOfDeathAndLifeStatus).Counter!.Value);

        // Normal attack gets +1 DMG AND decrements Crucible Usage 2 -> 1
        Assert.True(e2.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        var na = e2.Apply(new UseSkillCommand(PlayerId.P1, 0, [104, 105, 106]));
        Assert.True(na.Succeeded);
        Assert.Contains(na.EmittedEvents, ev => ev is DamageCalculatedEvent d && d.BonusDamage == 1 && d.FinalDamage == 3);
        Assert.Equal(1, e2.State.P1.Characters[0].EffectiveStatuses.First(s => s.StatusKey == MvpCurrentPack.CrucibleOfDeathAndLifeStatus).Counter!.Value);
    }

    [Fact]
    public void Illuga_Aedon_CostsTwoAlignedGeo_And_AzhdahaSkill3CostsAbsorbedElement()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var aedon = registry.GetActionDefinition(MvpCurrentPack.AedonCardId)!;
        Assert.Equal(2, aedon.Cost.MatchingElement);
        Assert.Equal(ElementType.Geo, aedon.Cost.FixedElement);

        var e = CreateEngine([2602, 1104, 1402], [1310, 1408, 2306], [], [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Pyro, DiceType.Pyro, DiceType.Pyro], registry);
        var az = e.State.P1.Characters[0] with { AbsorbedElement = ElementType.Pyro };
        var e2 = new MatchEngine(e.State.WithPlayer(e.State.P1 with { Characters = [az, e.State.P1.Characters[1], e.State.P1.Characters[2]] }), ruleProvider: registry);

        var cost = e2.GetEffectiveSkillCost(PlayerId.P1, 3)!;
        Assert.Equal(ElementType.Pyro, cost.FixedElement);
        Assert.Equal(3, cost.MatchingElement);

        // Paying with 3 Cryo must fail; paying with 3 Pyro succeeds
        Assert.False(e2.Apply(new UseSkillCommand(PlayerId.P1, 3, [100, 101, 102])).Succeeded);
        Assert.True(e2.Apply(new UseSkillCommand(PlayerId.P1, 3, [103, 104, 105])).Succeeded);
    }

    [Fact]
    public void Linnea_VirtualCards_SummonAndTriggerCorrectly()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine(
            [1614, 1612, 1315], [1104, 1402, 2602],
            [MvpCurrentPack.LumiImpressiveStrikeCardId, MvpCurrentPack.FriendlyCompanionCardId, MvpCurrentPack.FierceCompanionCardId],
            [DiceType.Geo, DiceType.Geo], registry
        );

        // Lumi Impressive Strike (cost 0) summons LumiSuperPowerForm (Usage 1)
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        var lumi = engine.State.P1.Summons.First(s => s.SummonKey == MvpCurrentPack.LumiSuperPowerSummon);
        Assert.Equal(1, lumi.Counter!.Value);

        // Friendly Companion (1 Geo) adds +1 Usage & immediately triggers Lumi's 2 Geo End Phase DMG (+1 from Linnea passive SummonDmgIncrease = 3 Geo)!
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 2, [100], TargetRefs: [lumi.InstanceId])).Succeeded);
        Assert.Equal(2, engine.State.P1.Summons.First(s => s.InstanceId == lumi.InstanceId).Counter!.Value);
        Assert.Equal(8, engine.State.P2.Characters[0].Hp); // 11 - (2 + 1) Geo

        // Fierce Companion (1 Geo) summons Fierce Companion (Usage 1)
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 3, [101])).Succeeded);
        Assert.Contains(engine.State.P1.Summons, s => s.SummonKey == MvpCurrentPack.FierceCompanionSummon);
    }

    [Fact]
    public void RevelrousBeats_CapsAtOneOmniPerType_And_FellDragonCapsAtFourEach()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        // Hand has 3 Artifacts (312004, 312019, 312021) and 0 Weapons -> ONLY +1 Omni (NOT +3!)
        var e1 = CreateEngine(
            [1104, 1402, 2602], [1310, 1408, 2306],
            [332055, 312004, 312019, 312021], [DiceType.Cryo, DiceType.Geo], registry
        );
        Assert.True(e1.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.Equal(1, e1.State.P1.Dice.Count(d => d.Type == DiceType.Omni));

        // Fell Dragon's Awakening caps discarded supports at 4 (Usage = 5) and summons at 4 (Effect = 5)
        var e2 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332051], [DiceType.Cryo, DiceType.Cryo], registry);
        var p1 = e2.State.P1 with { DiscardedSupportsCount = 7, DiscardedSummonsCount = 6 };
        var e2b = new MatchEngine(e2.State.WithPlayer(p1), ruleProvider: registry);
        Assert.True(e2b.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        var dragon = e2b.State.P1.Summons.First(s => s.SummonKey == MvpCurrentPack.FellDragonSummon);
        Assert.Equal(5, dragon.Counter!.Value);
        Assert.Equal(5, dragon.EffectValue);
    }

    [Fact]
    public void FishAndChips_ExcludesSatiated_And_SingYourHeartOut_RequiresAllNotSatiated()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [333013, 333027], [DiceType.Cryo, DiceType.Geo, DiceType.Hydro, DiceType.Pyro, DiceType.Anemo], registry);

        // Mark slot 0 (Chongyun) as already Satiated
        var c0 = engine.State.P1.Characters[0] with { IsFullThisRound = true };
        var e2 = new MatchEngine(engine.State.WithPlayer(engine.State.P1 with { Characters = [c0, engine.State.P1.Characters[1], engine.State.P1.Characters[2]] }), ruleProvider: registry);

        // Sing Your Heart Out MUST fail because Chongyun is already Satiated
        Assert.False(e2.Apply(new PlayCardCommand(PlayerId.P1, 2, [100, 101, 102])).Succeeded);

        // Fish and Chips succeeds, applies ONLY to non-Satiated slots 1 and 2
        Assert.True(e2.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.DoesNotContain(e2.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.FishAndChipsStatus);
        Assert.Contains(e2.State.P1.Characters[1].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.FishAndChipsStatus);
        Assert.Contains(e2.State.P1.Characters[2].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.FishAndChipsStatus);
    }

    [Fact]
    public void XenochromaticHuntersRay_TechniqueCostsTwoVoid()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [313001], [DiceType.Cryo, DiceType.Geo], registry);
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);

        Assert.False(engine.Apply(new UseTechniqueCommand(PlayerId.P1, [100])).Succeeded);
        Assert.True(engine.Apply(new UseTechniqueCommand(PlayerId.P1, [100, 101])).Succeeded);
        Assert.Equal(8, engine.State.P2.Characters[0].Hp);
    }

    [Fact]
    public void ApplyDiceReduction_ReducesMatchingElementBeforeUnaligned_MatchingGitcgRules()
    {
        var registry = MvpCurrentPack.CreateRegistry();

        // Master Adventurer (1 Geo + 1 Any) with Stormterror's Lair (-1) MUST become 1 Any (NOT 1 Geo!)
        var e1 = CreateEngine([1614, 1612, 1315], [1310, 1408, 2306], [321015, 216141], [DiceType.Geo, DiceType.Geo, DiceType.Hydro], registry);
        Assert.True(e1.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        var masterCost = e1.GetEffectiveCardCost(PlayerId.P1, 2)!;
        Assert.Equal(0, masterCost.MatchingElement);
        Assert.Equal(ElementType.None, masterCost.FixedElement);
        Assert.Equal(1, masterCost.Unaligned);
        // Must be payable with a single Hydro die!
        Assert.True(e1.Apply(new PlayCardCommand(PlayerId.P1, 2, [102])).Succeeded);

        // Normal Attack (1 Cryo + 2 Any) with Fish and Chips (-1) MUST become 2 Any (NOT 1 Cryo + 1 Any!)
        var e2 = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [333013], [DiceType.Hydro, DiceType.Geo, DiceType.Pyro, DiceType.Anemo], registry);
        Assert.True(e2.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        var naCost = e2.GetEffectiveSkillCost(PlayerId.P1, 0)!;
        Assert.Equal(0, naCost.MatchingElement);
        Assert.Equal(2, naCost.Unaligned);
        Assert.True(e2.Apply(new UseSkillCommand(PlayerId.P1, 0, [102, 103])).Succeeded);
    }
}
