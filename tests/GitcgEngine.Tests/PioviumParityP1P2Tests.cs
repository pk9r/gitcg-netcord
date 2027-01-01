using GitcgEngine.Cards;
using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class PioviumParityP1P2Tests
{
    private static MatchEngine CreateEngine(
        int[] p1Roles,
        int[] p2Roles,
        int[] p1Hand,
        DiceType[] p1Dice,
        CardDefinitionRegistry registry,
        int[]? p1Deck = null,
        DiceType[]? p2Dice = null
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
            InitialDeckActionCardIds = p1Deck ?? Enumerable.Repeat(332004, 30).ToArray(),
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
            Deck = Enumerable.Range(0, 15).Select(i => new CardInstance(250 + i, MaybeKnown<int>.Known(332004))).ToArray(),
            Dice = (p2Dice ?? [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Omni]).Select((t, i) => new DieInstance(300 + i, t)).ToArray()
        };

        return new MatchEngine(
            baseState with { Round = 1, Phase = GamePhase.ActionPhase, ActivePlayer = PlayerId.P1, P1 = p1, P2 = p2, NextInstanceId = 500 },
            ruleProvider: registry
        );
    }

    [Fact]
    public void GoldflameDetonation_DealsStandbyPiercingBeforeActivePyro()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine([2306, 1310, 1408], [1104, 1402, 2602], [], [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro], registry);
        var c0 = engine.State.P1.Characters[0] with { Energy = 2 };
        var e2 = new MatchEngine(engine.State.WithPlayer(engine.State.P1 with { Characters = [c0, engine.State.P1.Characters[1], engine.State.P1.Characters[2]] }), ruleProvider: registry);

        var res = e2.Apply(new UseSkillCommand(PlayerId.P1, 2, [100, 101, 102]));
        Assert.True(res.Succeeded);

        var dmgEvents = res.EmittedEvents.OfType<DamageCalculatedEvent>().ToArray();
        Assert.True(dmgEvents.Length >= 3);
        Assert.True(dmgEvents[0].IsPiercing);
        Assert.Equal(ElementType.Pyro, dmgEvents[^1].Element);
    }

    [Fact]
    public void GoldenTroupesReward_DoesNotWasteExcessRecompense()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        // Give Azhdaha slot 0 Golden Troupe with 2 Recompense, then play 1-cost Talent (Lunar Cycles Unending is 2; use Fish? No, Golden Troupe triggers on Talent/ES; use Mavuika Talent 213151 cost 1!)
        var engine = CreateEngine([1315, 1104, 2602], [1310, 1408, 2306], [213151], [DiceType.Pyro], registry);
        var gt = new StatusInstance(400, 312025, MvpCurrentPack.GoldenTroupesRewardStatus, new CounterState(CounterKind.Stack, 2));
        var c0 = engine.State.P1.Characters[0] with { ArtifactCardId = 312025, Statuses = [gt] };
        var e2 = new MatchEngine(engine.State.WithPlayer(engine.State.P1 with { Characters = [c0, engine.State.P1.Characters[1], engine.State.P1.Characters[2]] }), ruleProvider: registry);

        Assert.Equal(0, e2.GetEffectiveCardCost(PlayerId.P1, 1)!.TotalDice);
        Assert.True(e2.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        // 2 - 1 = 1 Recompense MUST remain!
        var remaining = e2.State.P1.Characters[0].EffectiveStatuses.First(s => s.StatusKey == MvpCurrentPack.GoldenTroupesRewardStatus);
        Assert.Equal(1, remaining.Counter!.Value);
    }

    [Fact]
    public void ConductorsTopHat_DoesNotTriggerWhenHandEmpty()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [], [DiceType.Cryo, DiceType.Geo], registry);
        var hat = new StatusInstance(400, 312030, MvpCurrentPack.ConductorsTopHatStatus);
        var c1 = engine.State.P1.Characters[1] with { ArtifactCardId = 312030, Statuses = [hat] };
        var e2 = new MatchEngine(engine.State.WithPlayer(engine.State.P1 with { Characters = [engine.State.P1.Characters[0], c1, engine.State.P1.Characters[2]] }), ruleProvider: registry);

        Assert.True(e2.Apply(new SwitchCharacterCommand(PlayerId.P1, 1, [100])).Succeeded);
        Assert.DoesNotContain(e2.State.P1.TeamStatuses, s => s.StatusKey == MvpCurrentPack.ConductorsDiscountStatus);
        Assert.DoesNotContain(e2.State.P1.Dice, d => d.Type == DiceType.Omni);
    }

    [Fact]
    public void LakkaberryPie_ExpiresAtEndOfRound()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [333031], [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo], registry);
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101, 102, 103], TargetRefs: [0])).Succeeded);
        Assert.Contains(engine.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.LakkaberryPieStatus && s.Counter?.Value == 2);

        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);

        // Unused charges MUST be gone at the start of Round 2!
        Assert.DoesNotContain(engine.State.P1.Characters[0].EffectiveStatuses, s => s.StatusKey == MvpCurrentPack.LakkaberryPieStatus);
    }

    [Fact]
    public void StreamingSong_RequiresThreeElements_And_CapsDmgAndHealAtThreePerRound()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        // Mono-Pyro team cannot play Streaming Song
        var mono = CreateEngine([1310, 1315, 2306], [1104, 1402, 2602], [330015], [DiceType.Pyro, DiceType.Pyro], registry);
        var fail = mono.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101]));
        Assert.False(fail.Succeeded);
        Assert.Equal("ELEMENT_DIVERSITY_REQUIRED", fail.ErrorCode);

        // Rainbow team succeeds; 4th reaction in same round must NOT gain +1 DMG or heal
        var rainbow = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [330015], [DiceType.Cryo, DiceType.Cryo], registry);
        var injured = rainbow.State.P1.Characters[0] with { Hp = 3 };
        var r2 = new MatchEngine(rainbow.State.WithPlayer(rainbow.State.P1 with { Characters = [injured, rainbow.State.P1.Characters[1], rainbow.State.P1.Characters[2]] }), ruleProvider: registry);
        Assert.True(r2.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);

        var st = r2.State;
        for (var i = 0; i < 4; i++)
        {
            var opp0 = st.P2.Characters[0] with { Hp = 10, AppliedElements = [ElementType.Pyro] };
            st = st.WithPlayer(st.P2 with { Characters = [opp0, st.P2.Characters[1], st.P2.Characters[2]] });
            var ev = new List<MatchEvent>();
            st = r2.Combat.DealDamage(st, new DamageRequest(PlayerId.P1, PlayerId.P2, 0, ElementType.Cryo, 1), r2.Triggers, i + 2, null, ev);
            if (i < 3)
            {
                Assert.Contains(ev, e => e is DamageCalculatedEvent d && d.ReactionBonus == 3); // Melt(+2) + StreamingSong(+1)
            }
            else
            {
                Assert.Contains(ev, e => e is DamageCalculatedEvent d && d.ReactionBonus == 2); // Melt(+2) only!
            }
        }
        Assert.Equal(6, st.P1.Characters[0].Hp); // 3 + 3 capped heals = 6
    }

    [Fact]
    public void ActionFilters_Lyresong_BlessingFromM_LeavingAndShifts_And_FreeCardFilters_Work()
    {
        var registry = MvpCurrentPack.CreateRegistry();

        // Lyresong rejected without equipped artifact
        var eLyre = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332024], [], registry);
        Assert.False(eLyre.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);

        // Blessing From 'M' rejected without summon
        var eM = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332054], [], registry);
        Assert.False(eM.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);

        // Changing Shifts & Leave It to Me! rejected with no alive standby
        var eSolo = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332002, 332006], [], registry);
        var d1 = eSolo.State.P1.Characters[1] with { IsDefeated = true, Hp = 0 };
        var d2 = eSolo.State.P1.Characters[2] with { IsDefeated = true, Hp = 0 };
        var eSolo2 = new MatchEngine(eSolo.State.WithPlayer(eSolo.State.P1 with { Characters = [eSolo.State.P1.Characters[0], d1, d2] }), ruleProvider: registry);
        Assert.False(eSolo2.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.False(eSolo2.Apply(new PlayCardCommand(PlayerId.P1, 2, [])).Succeeded);

        // Frostmoon / Ascendant Gleam skip 0-cost cards (332002) and target non-free card (332004)
        var eFree = CreateEngine([1217, 1612, 1614], [1310, 1408, 2306], [331721, 332002, 332004], [], registry, p1Deck: [332002, 332004]);
        Assert.True(eFree.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.Equal(0, eFree.State.P1.Hand.First(c => c.InstanceId == 2).CostReduction); // 0-cost skipped!
        Assert.Equal(1, eFree.State.P1.Hand.First(c => c.InstanceId == 3).CostReduction); // 1-cost reduced!
        Assert.Equal(0, eFree.State.P1.Deck[0].CostReduction); // 0-cost skipped!
        Assert.Equal(1, eFree.State.P1.Deck[1].CostReduction); // 1-cost reduced!

        // Genius's Upgrade Technique skips already-Empowered cards
        var eGen = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332060, 332019, 332004, 332001], [], registry);
        var h = eGen.State.P1.Hand.ToList();
        h[1] = h[1] with { HasEmpowerment = true }; // 332019 (cost 3) already Empowered
        var eGen2 = new MatchEngine(eGen.State.WithPlayer(eGen.State.P1 with { Hand = h }), ruleProvider: registry);
        Assert.True(eGen2.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.True(eGen2.State.P1.Hand.First(c => c.InstanceId == 3).HasEmpowerment); // 332004 (cost 1) empowered
        Assert.True(eGen2.State.P1.Hand.First(c => c.InstanceId == 4).HasEmpowerment); // 332001 (cost 2) empowered
    }

    [Fact]
    public void TechniqueTag_OnXenochromaticHuntersRay_WorksForAwesomeBro()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        Assert.Contains("technique", registry.GetActionDefinition(313001)!.Tags);

        var e = CreateEngine([1104, 1402, 2602], [1310, 1408, 2306], [332050], [DiceType.Cryo], registry, p1Deck: [313001, 332004]);
        Assert.True(e.Apply(new PlayCardCommand(PlayerId.P1, 1, [100])).Succeeded);
        var drawn = e.State.P1.Hand.First(c => c.CardId.TryGetValue(out var cid) && cid == 313001);
        Assert.True(e.Apply(new PlayCardCommand(PlayerId.P1, drawn.InstanceId, [])).Succeeded);
        Assert.Contains(e.State.P1.Dice, d => d.Type == DiceType.Omni);
    }

    [Fact]
    public void MoondriftHarmony_CostsTwoGeo_AndSummonsMoondrift()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var def = registry.GetActionDefinition(MvpCurrentPack.MoondriftHarmonyCardId);
        Assert.NotNull(def);
        Assert.Equal(211, def.CardId);
        Assert.Equal(DiceCost.Aligned(ElementType.Geo, 2), def.Cost);

        // Rejected with only 1 Geo die
        var eInsufficient = CreateEngine([1217, 1612, 1614], [1310, 1408, 2306], [MvpCurrentPack.MoondriftHarmonyCardId], [DiceType.Geo], registry);
        Assert.False(eInsufficient.Apply(new PlayCardCommand(PlayerId.P1, 1, [100])).Succeeded);

        // Succeeds with 2 Geo dice and summons moondrift
        var e = CreateEngine([1217, 1612, 1614], [1310, 1408, 2306], [MvpCurrentPack.MoondriftHarmonyCardId], [DiceType.Geo, DiceType.Geo], registry);
        Assert.True(e.Apply(new PlayCardCommand(PlayerId.P1, 1, [100, 101])).Succeeded);
        Assert.Empty(e.State.P1.Dice);
        Assert.Contains(e.State.P1.Summons, s => s.SummonKey == MvpCurrentPack.MoondriftSummon);
    }

    [Fact]
    public void SilverCapybara_PreservesFerocityOnRefresh_AndDealsDamageWhenDepletedByMasterAdventurer()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var e = CreateEngine([1614, 1612, 1217], [1614, 1310, 1408], [MvpCurrentPack.SilverCapybaraCardId, MvpCurrentPack.SilverCapybaraCardId, MvpCurrentPack.LumiImpressiveStrikeCardId], [DiceType.Geo, DiceType.Geo], registry);

        // Summon Silver Capybara (Usage 2, ferocity 0) + Lumi (Usage 1)
        Assert.True(e.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.True(e.Apply(new PlayCardCommand(PlayerId.P1, 3, [])).Succeeded);

        // End round -> Lumi deals DMG (ferocity -> 1), Silver Capybara usage 2 -> 1
        Assert.True(e.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        Assert.True(e.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        var capAfterR1 = e.State.P1.Summons.First(s => s.SummonKey == MvpCurrentPack.SilverCapybaraSummon);
        Assert.Equal(1, capAfterR1.Counter?.Value);
        Assert.Equal(1, capAfterR1.EffectValue);

        // Advance to ActionPhase R2 for refreshing Silver Capybara (preserves ferocity = 1)
        var r2Ready = new MatchEngine(e.State with { Phase = GamePhase.ActionPhase, ActivePlayer = PlayerId.P1 }, ruleProvider: registry);
        Assert.True(r2Ready.Apply(new PlayCardCommand(PlayerId.P1, 2, [])).Succeeded);
        var capAfterRefresh = r2Ready.State.P1.Summons.First(s => s.SummonKey == MvpCurrentPack.SilverCapybaraSummon);
        Assert.Equal(3, capAfterRefresh.Counter?.Value);
        Assert.Equal(1, capAfterRefresh.EffectValue);

        // Simulate opponent Linnea equipped with Master Adventurer removing P1's last usage (1 -> 0)
        var p1Summons = r2Ready.State.P1.Summons.ToList();
        p1Summons[0] = capAfterRefresh with { Counter = new CounterState(CounterKind.Usage, 1), EffectValue = 2 };
        var p2Active = r2Ready.State.P2.Characters[0];
        var p2Chars = r2Ready.State.P2.Characters.ToList();
        p2Chars[0] = p2Active with
        {
            TalentCardId = 216141,
            Statuses = [.. p2Active.EffectiveStatuses, new StatusInstance(900, 216141, MvpCurrentPack.MasterAdventurerStatus, new CounterState(CounterKind.Usage, 1))]
        };
        var p2HpBefore = p2Chars[0].Hp;
        var st = r2Ready.State
            .WithPlayer(r2Ready.State.P1 with { Summons = p1Summons, HasDeclaredRoundEnd = true })
            .WithPlayer(r2Ready.State.P2 with
            {
                Characters = p2Chars,
                Dice = [new DieInstance(500, DiceType.Geo)]
            }) with
        {
            Phase = GamePhase.ActionPhase,
            ActivePlayer = PlayerId.P2
        };
        var e2 = new MatchEngine(st, ruleProvider: registry);

        // P2 Linnea NA triggers Master Adventurer -> depletes P1 Silver Capybara (1 -> 0) -> P1 deals 2 Physical DMG to P2 active!
        Assert.True(e2.Apply(new UseSkillCommand(PlayerId.P2, 0, [500])).Succeeded);
        Assert.DoesNotContain(e2.State.P1.Summons, s => s.SummonKey == MvpCurrentPack.SilverCapybaraSummon);
        Assert.Equal(p2HpBefore - 2, e2.State.P2.Characters[0].Hp);
    }

    [Fact]
    public void SilverCapybara_AtZeroFerocity_StillDealsZeroPhysicalDamageOnDisposal()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var e = CreateEngine([1614, 1612, 1217], [1310, 1408, 2306], [MvpCurrentPack.SilverCapybaraCardId], [DiceType.Geo], registry);
        Assert.True(e.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        // Linnea's passive triggers when Silver Capybara enters (via TryAddOrRefreshSummon)
        Assert.Contains(e.State.P1.TeamStatuses, s => s.StatusKey == MvpCurrentPack.SummonDmgIncreaseStatus);

        // Set Silver Capybara to Usage 1, ferocity 0, and remove Linnea's SummonDmgIncreaseStatus so raw 0 DMG is verified
        var p1Summons = e.State.P1.Summons.Select(s => s with { Counter = new CounterState(CounterKind.Usage, 1), EffectValue = 0 }).ToArray();
        var p1Statuses = e.State.P1.TeamStatuses.Where(s => s.StatusKey != MvpCurrentPack.SummonDmgIncreaseStatus).ToArray();
        var e2 = new MatchEngine(e.State.WithPlayer(e.State.P1 with { Summons = p1Summons, TeamStatuses = p1Statuses }), ruleProvider: registry);

        Assert.True(e2.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        var res = e2.Apply(new DeclareEndRoundCommand(PlayerId.P2));
        Assert.True(res.Succeeded);
        Assert.DoesNotContain(e2.State.P1.Summons, s => s.SummonKey == MvpCurrentPack.SilverCapybaraSummon);
        Assert.Contains(res.EmittedEvents.OfType<DamageCalculatedEvent>(), d =>
            d.PlayerSide == PlayerId.P1 &&
            d.TargetPlayer == PlayerId.P2 &&
            d.Element == ElementType.Physical &&
            d.BaseDamage == 0 &&
            d.FinalDamage == 0);
    }
}
