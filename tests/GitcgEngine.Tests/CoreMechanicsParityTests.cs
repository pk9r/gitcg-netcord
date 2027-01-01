using GitcgEngine.Cards;
using GitcgEngine.Cards.Handlers;
using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class CoreMechanicsParityTests
{
    private static MatchEngine CreateActionEngine(
        int[] p1Roles,
        int[] p2Roles,
        int[] p1Hand,
        DiceType[] p1Dice,
        CardDefinitionRegistry registry,
        int[]? p2Hand = null,
        DiceType[]? p2Dice = null,
        PlayerId activePlayer = PlayerId.P1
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
            Deck = Enumerable.Repeat(332004, 15).Select((id, i) => new CardInstance(50 + i, MaybeKnown<int>.Known(id))).ToArray(),
            Dice = p1Dice.Select((t, i) => new DieInstance(100 + i, t)).ToArray(),
            InitialDeckActionCardIds = Enumerable.Repeat(332004, 30).ToArray(),
            CanChargedThisAction = p1Dice.Length % 2 == 0
        };
        var p2 = baseState.P2 with
        {
            ActiveCharacterIndex = 0,
            Characters = p2Roles.Select((id, slot) =>
            {
                var r = registry.GetRoleDefinition(id)!;
                return CharacterState.CreateInitial(slot, id, r.MaxHp, r.MaxEnergy) with
                {
                    FightingSpirit = id == 1315 ? 0 : null
                };
            }).ToArray(),
            Hand = (p2Hand ?? []).Select((id, i) => new CardInstance(30 + i, MaybeKnown<int>.Known(id))).ToArray(),
            Deck = Enumerable.Repeat(332004, 15).Select((id, i) => new CardInstance(80 + i, MaybeKnown<int>.Known(id))).ToArray(),
            Dice = (p2Dice ?? []).Select((t, i) => new DieInstance(200 + i, t)).ToArray(),
            InitialDeckActionCardIds = Enumerable.Repeat(332004, 30).ToArray(),
            CanChargedThisAction = (p2Dice?.Length ?? 0) % 2 == 0
        };

        return new MatchEngine(
            baseState with { Round = 1, Phase = GamePhase.ActionPhase, ActivePlayer = activePlayer, P1 = p1, P2 = p2 },
            ruleProvider: registry
        );
    }

    [Fact]
    public void DefeatSwitch_PassesTurnToDefeatedPlayer_AndFiresBeforeAction()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine([1104, 1402, 2602], [1310, 1408, 2306], [], [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo], registry);

        // Drop P2 active HP to 2 so Chongyun ES (3 Cryo) defeats it
        var p2Chars = engine.State.P2.Characters.ToList();
        p2Chars[0] = p2Chars[0] with { Hp = 2 };
        var p2Statuses = new[]
        {
            new StatusInstance(900, 1408, MvpCurrentPack.TenkoThunderboltsStatus, new CounterState(CounterKind.Usage, 1))
        };
        engine = new MatchEngine(engine.State.WithPlayer(engine.State.P2 with { Characters = p2Chars, TeamStatuses = p2Statuses }), ruleProvider: registry);

        var p1HpBefore = engine.State.P1.Characters[0].Hp;
        var skillRes = engine.Apply(new UseSkillCommand(PlayerId.P1, 1, [100, 101, 102]));
        Assert.True(skillRes.Succeeded);
        Assert.Equal(PlayerId.P2, engine.State.PendingDefeatSwitchPlayer);
        Assert.True(engine.State.PendingTurnPassAfterDefeatSwitch);
        Assert.Equal(PlayerId.P1, engine.State.ActivePlayer);

        // P2 chooses slot 1 -> turn passes to P2 and Tenko Thunderbolts fires (3 Electro DMG to P1 active)
        var selRes = engine.Apply(new SelectNextActiveAfterDefeatCommand(PlayerId.P2, 1));
        Assert.True(selRes.Succeeded);
        Assert.Null(engine.State.PendingDefeatSwitchPlayer);
        Assert.False(engine.State.PendingTurnPassAfterDefeatSwitch);
        Assert.Equal(PlayerId.P2, engine.State.ActivePlayer);
        Assert.Equal(p1HpBefore - 3, engine.State.P1.Characters[0].Hp);
    }

    [Fact]
    public void EndPhase_PausesOnSummonDefeat_AndResumesRemainingStagesAfterSwitch()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine([1310, 1402, 2602], [1104, 1408, 2306], [], [], registry);

        // P1 has Grin-Malkin Hat (1 Pyro DMG); P2 active has 1 HP
        var p2Chars = engine.State.P2.Characters.ToList();
        p2Chars[0] = p2Chars[0] with { Hp = 1 };
        var p1Summons = new[] { new SummonInstance(901, 1310, MvpCurrentPack.GrinMalkinHatSummon, ElementType.Pyro, new CounterState(CounterKind.Usage, 1)) };
        engine = new MatchEngine(
            engine.State
                .WithPlayer(engine.State.P1 with { Summons = p1Summons })
                .WithPlayer(engine.State.P2 with { Characters = p2Chars }),
            ruleProvider: registry
        );

        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        var endRes = engine.Apply(new DeclareEndRoundCommand(PlayerId.P2));
        Assert.True(endRes.Succeeded);
        Assert.Equal(GamePhase.EndPhase, engine.State.Phase);
        Assert.Equal(PlayerId.P2, engine.State.PendingDefeatSwitchPlayer);
        Assert.NotNull(engine.State.PendingEndPhaseResume);
        Assert.Empty(engine.State.P1.Hand); // Draw 2 has NOT executed yet

        // P2 chooses replacement -> End Phase resumes cleanly, draws 2 for both players, advances to Round 2 RollPhase
        var resumeRes = engine.Apply(new SelectNextActiveAfterDefeatCommand(PlayerId.P2, 1));
        Assert.True(resumeRes.Succeeded);
        Assert.Null(engine.State.PendingEndPhaseResume);
        Assert.Equal(GamePhase.RollPhase, engine.State.Phase);
        Assert.Equal(2, engine.State.Round);
        Assert.Equal(2, engine.State.P1.Hand.Count);
        Assert.Equal(2, engine.State.P2.Hand.Count);
    }

    [Fact]
    public void DeclareEndRound_FiresBeforeCharacterActionForOpponent()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine(
            [1104, 1402, 2602],
            [1408, 1310, 2306],
            [],
            [],
            registry
        );
        var p2Statuses = new[] { new StatusInstance(900, 1408, MvpCurrentPack.TenkoThunderboltsStatus, new CounterState(CounterKind.Usage, 1)) };
        engine = new MatchEngine(engine.State.WithPlayer(engine.State.P2 with { TeamStatuses = p2Statuses }), ruleProvider: registry);

        var p1HpBefore = engine.State.P1.Characters[0].Hp;
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        Assert.Equal(PlayerId.P2, engine.State.ActivePlayer);
        Assert.Equal(p1HpBefore - 3, engine.State.P1.Characters[0].Hp);
    }

    [Fact]
    public void PreparedSkill_FlamestriderFullThrottle_ExecutesOnNextTurn_AndGrantsTwoOmniNextRound()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine(
            [1315, 1402, 2602],
            [1104, 1408, 2306],
            [],
            [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro],
            registry
        );

        // Give Mavuika Flamestrider: Full Throttle (2 usages) + Nightsoul's Blessing (2 points)
        var chars = engine.State.P1.Characters.ToList();
        chars[0] = chars[0] with
        {
            TechniqueCardId = MvpCurrentPack.FlamestriderFullThrottleCardId,
            TechniqueUsages = 2,
            Statuses = [new StatusInstance(901, 1315, MvpCurrentPack.NightsoulBlessingStatus, new CounterState(CounterKind.Stack, 2))]
        };
        engine = new MatchEngine(engine.State.WithPlayer(engine.State.P1 with { Characters = chars }), ruleProvider: registry);

        // Use Full Throttle (2 Void) -> prepares skill, passes turn to P2
        Assert.True(engine.Apply(new UseTechniqueCommand(PlayerId.P1, [100, 101])).Succeeded);
        Assert.NotNull(engine.State.P1.Characters[0].PreparedSkill);
        Assert.Equal(PlayerId.P2, engine.State.ActivePlayer);

        // P2 ends round -> turn returns to P1 -> PreparedSkill auto-triggers immediately, adds FlamestriderFullThrottleInEffectStatus!
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        Assert.Null(engine.State.P1.Characters[0].PreparedSkill);
        Assert.Contains(engine.State.P1.TeamStatuses, s => s.StatusKey == MvpCurrentPack.FlamestriderFullThrottleInEffectStatus);

        // P1 ends round -> Round 2 RollPhase -> both roll -> ActionPhase starts -> P1 gains 2 Omni dice!
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        Assert.Equal(GamePhase.RollPhase, engine.State.Phase);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, Enumerable.Repeat(DiceType.Cryo, 8).ToArray())).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [], IsReroll: true)).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, Enumerable.Repeat(DiceType.Hydro, 8).ToArray())).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: true)).Succeeded);

        Assert.Equal(GamePhase.ActionPhase, engine.State.Phase);
        Assert.Equal(2, engine.State.P1.Dice.Count(d => d.Type == DiceType.Omni));
        Assert.DoesNotContain(engine.State.P1.TeamStatuses, s => s.StatusKey == MvpCurrentPack.FlamestriderFullThrottleInEffectStatus);
    }

    [Fact]
    public void MaxDiceCap_AndTuneValidation_AndPlungingStatusLifecycle()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var fifteenDice = Enumerable.Repeat(DiceType.Cryo, 15).ToArray();
        // 332001 costs 2 Unaligned, generates +2 Omni -> after spending 2 from 15 (13 left), let's start with 17? Instead use 332031?
        // Use 332054? Simplest: start with 15 dice and use Undersea Treasure (0-cost, +1 die) twice -> 15 -> 16 -> 16 capped!
        var engine = CreateActionEngine(
            [1104, 1402, 2602],
            [1310, 1408, 2306],
            [MvpCurrentPack.UnderseaTreasureCardId, MvpCurrentPack.UnderseaTreasureCardId, 332032, 332004],
            fifteenDice,
            registry
        );

        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [])).Succeeded);
        Assert.Equal(GameConstants.MaxDice, engine.State.P1.Dice.Count);
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 2, [])).Succeeded);
        Assert.Equal(GameConstants.MaxDice, engine.State.P1.Dice.Count);

        // Give P1 an Omni die to verify tuning Omni is rejected
        var withOmni = engine.State.P1.Dice.ToList();
        withOmni[0] = withOmni[0] with { Type = DiceType.Omni };
        engine = new MatchEngine(engine.State.WithPlayer(engine.State.P1 with { Dice = withOmni }), ruleProvider: registry);

        var omniDie = engine.State.P1.Dice.First(d => d.Type == DiceType.Omni);
        var tuneOmni = engine.Apply(new TuneCardCommand(PlayerId.P1, 4, omniDie.DieId));
        Assert.False(tuneOmni.Succeeded);
        Assert.Equal("INVALID_TUNE_DIE", tuneOmni.ErrorCode);

        // Tuning Cryo die while active is Chongyun (Cryo) is rejected
        var cryoDie = engine.State.P1.Dice.First(d => d.Type == DiceType.Cryo);
        var tuneSame = engine.Apply(new TuneCardCommand(PlayerId.P1, 4, cryoDie.DieId));
        Assert.False(tuneSame.Succeeded);
        Assert.Equal("INVALID_TUNE_DIE", tuneSame.ErrorCode);

        // Switching to Razor (Electro) sets PlungingStatus = Ready, and tuning Cryo -> Electro does NOT trigger Countdown selfDiscard
        Assert.True(engine.Apply(new SwitchCharacterCommand(PlayerId.P1, 1, [cryoDie.DieId])).Succeeded);
        Assert.Equal(PlungingStatus.Ready, engine.State.P1.PlungingStatus);

        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        var cryoDie2 = engine.State.P1.Dice.First(d => d.Type == DiceType.Cryo);
        var deckCountBefore = engine.State.P1.Deck.Count;
        Assert.True(engine.Apply(new TuneCardCommand(PlayerId.P1, 3, cryoDie2.DieId)).Succeeded); // tune Countdown 332032
        Assert.Equal(deckCountBefore, engine.State.P1.Deck.Count); // Countdown did NOT insert Countdown: 2 on Tune

        // Using a skill clears PlungingStatus back to None
        var electroDie = engine.State.P1.Dice.First(d => d.Type == DiceType.Electro);
        var twoAny = engine.State.P1.Dice.Where(d => d.DieId != electroDie.DieId).Take(2).Select(d => d.DieId).ToArray();
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 0, [electroDie.DieId, .. twoAny])).Succeeded);
        Assert.Equal(PlungingStatus.None, engine.State.P1.PlungingStatus);
    }

    [Fact]
    public void SubmitChoice_ForwardsRuleProviderAndRng()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = CreateActionEngine([1315, 1402, 2602], [1104, 1408, 2306], [], [DiceType.Pyro], registry);
        var choice = new PendingChoice("test_choice", PlayerId.P1, ChoiceKind.CardFromOptions, 1, 1, [1, 2, 3], "mavuika_flamestrider");
        engine = new MatchEngine(engine.State with { PendingChoice = choice }, ruleProvider: registry);

        var res = engine.Apply(new SubmitChoiceCommand(PlayerId.P1, "test_choice", [1]));
        Assert.True(res.Succeeded);
        Assert.Contains(engine.State.P1.Hand, c => c.CardId == MaybeKnown<int>.Known(MvpCurrentPack.FlamestriderFullThrottleCardId));
    }
}
