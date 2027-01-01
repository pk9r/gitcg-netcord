using System.Text.Json;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using GitcgEngine.Serialization;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class PhaseAndDiceTests
{
    private static readonly DeckSetup Deck1 = new([1614, 1315, 1612], Enumerable.Range(332001, 30).ToArray());
    private static readonly DeckSetup Deck2 = new([1310, 1408, 2306], Enumerable.Range(312001, 30).ToArray());

    private sealed class StubRuleProvider : IMatchRuleProvider
    {
        public ElementType? GetCharacterElement(int characterCardId) => characterCardId switch
        {
            1614 or 1612 => ElementType.Geo,
            1315 or 1310 or 2306 => ElementType.Pyro,
            1408 => ElementType.Electro,
            _ => ElementType.Physical
        };

        public SkillExecutionSpec? GetSkill(int characterCardId, int skillIndex) => skillIndex switch
        {
            0 => new SkillExecutionSpec(SkillType.NormalAttack, DiceCost.Aligned(ElementType.Pyro, 1, 2), EnergyGain: 1, Resolve: ctx =>
            {
                var opp = ctx.Player.Opponent();
                var oppActive = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
                ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(ctx.Player, opp, oppActive, ElementType.Pyro, 2), ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
            }),
            1 => new SkillExecutionSpec(SkillType.ElementalSkill, DiceCost.Aligned(ElementType.Pyro, 3), EnergyGain: 1, Resolve: ctx =>
            {
                var opp = ctx.Player.Opponent();
                var oppActive = ctx.State.GetPlayer(opp).ActiveCharacterIndex;
                ctx.State = ctx.Combat.DealDamage(ctx.State, new DamageRequest(ctx.Player, opp, oppActive, ElementType.Pyro, 10), ctx.Triggers, ctx.CommandSeq, ctx.TimestampUtc, ctx.EmittedEvents);
            }),
            _ => null
        };
    }

    private static MatchEngine StartToActionPhase(RngMode mode = RngMode.Simulated, IMatchRuleProvider? provider = null)
    {
        var engine = new MatchEngine(provider);
        Assert.True(engine.Apply(new StartMatchCommand("6.x", mode, Deck1, Deck2, Seed: 77UL, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P1, 0)).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P2, 0)).Succeeded);

        if (mode == RngMode.Simulated)
        {
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [], IsReroll: false)).Succeeded);
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [], IsReroll: true, RerollDieIds: [])).Succeeded);
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: false)).Succeeded);
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: true, RerollDieIds: [])).Succeeded);
        }
        else
        {
            var p1Dice = new[] { DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Geo, DiceType.Unknown, DiceType.Unknown, DiceType.Omni, DiceType.Hydro };
            var p2Dice = Enumerable.Repeat(DiceType.Unknown, 8).ToArray();
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, p1Dice, IsReroll: false)).Succeeded);
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [], IsReroll: true, RerollDieIds: [])).Succeeded);
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, p2Dice, IsReroll: false)).Succeeded);
            Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: true, RerollDieIds: [])).Succeeded);
        }

        Assert.Equal(GamePhase.ActionPhase, engine.State.Phase);
        return engine;
    }

    [Fact]
    public void DicePaymentValidator_SupportsOmniMatchingSameAndExternalUnknown()
    {
        var p1 = new PlayerState(
            PlayerId.P1, 0, [], [], [], [],
            Dice:
            [
                new DieInstance(1, DiceType.Pyro),
                new DieInstance(2, DiceType.Omni),
                new DieInstance(3, DiceType.Hydro),
                new DieInstance(4, DiceType.Unknown)
            ],
            [], [], []
        );

        Assert.True(DicePaymentValidator.TryValidatePayment(p1, RngMode.Simulated, [1, 2, 3], DiceCost.Aligned(ElementType.Pyro, 2, 1), out _, out _, out _));
        Assert.False(DicePaymentValidator.TryValidatePayment(p1, RngMode.Simulated, [1, 3, 4], DiceCost.Aligned(ElementType.Pyro, 2, 1), out _, out var errSim, out _));
        Assert.Equal("UNKNOWN_DIE_NOT_ALLOWED", errSim);

        Assert.True(DicePaymentValidator.TryValidatePayment(p1, RngMode.External, [1, 3, 4], DiceCost.Aligned(ElementType.Pyro, 2, 1), out _, out _, out _));
        Assert.False(DicePaymentValidator.TryValidatePayment(p1, RngMode.Simulated, [1, 3], DiceCost.Aligned(ElementType.Pyro, 2), out _, out var errMatch, out _));
        Assert.Equal("INSUFFICIENT_MATCHING_DICE", errMatch);
    }

    [Fact]
    public void TuneIsFastAction_WhileCombatSwitchPassesTurn()
    {
        var engine = StartToActionPhase(RngMode.External, new StubRuleProvider());
        var handCard = engine.State.P1.Hand[0];
        var geoDie = engine.State.P1.Dice.First(d => d.Type == DiceType.Hydro);

        var tune = engine.Apply(new TuneCardCommand(PlayerId.P1, handCard.InstanceId, geoDie.DieId));
        Assert.True(tune.Succeeded);
        Assert.Equal(PlayerId.P1, engine.State.ActivePlayer);
        Assert.Equal(DiceType.Geo, engine.State.P1.Dice.First(d => d.DieId == geoDie.DieId).Type);

        var spendDie = engine.State.P1.Dice[0];
        var sw = engine.Apply(new SwitchCharacterCommand(PlayerId.P1, 1, [spendDie.DieId]));
        Assert.True(sw.Succeeded);
        Assert.Equal(1, engine.State.P1.ActiveCharacterIndex);
        Assert.Equal(PlayerId.P2, engine.State.ActivePlayer);
    }

    [Fact]
    public void FrozenCharacter_CannotUseSkill()
    {
        var engine = StartToActionPhase(RngMode.External, new StubRuleProvider());
        var p1 = engine.State.P1;
        var frozenChar = p1.Characters[0] with { Statuses = [new StatusInstance(999, 0, CoreStatusKeys.Frozen, new CounterState(CounterKind.DurationRounds, 1))] };
        var state = engine.State.WithPlayer(p1 with { Characters = [frozenChar, p1.Characters[1], p1.Characters[2]] });
        var frozenEngine = new MatchEngine(state, ruleProvider: new StubRuleProvider());

        var spend = state.P1.Dice.Take(3).Select(d => d.DieId).ToArray();
        var res = frozenEngine.Apply(new UseSkillCommand(PlayerId.P1, 0, spend));
        Assert.False(res.Succeeded);
        Assert.Equal("CHARACTER_FROZEN", res.ErrorCode);
    }

    [Fact]
    public void DefeatDuringSkill_RequiresSelectNextActiveAfterDefeat()
    {
        var engine = StartToActionPhase(RngMode.External, new StubRuleProvider());
        var pyroIds = engine.State.P1.Dice.Where(d => d.Type == DiceType.Pyro).Take(3).Select(d => d.DieId).ToArray();

        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, pyroIds)).Succeeded);
        Assert.Equal(PlayerId.P2, engine.State.PendingDefeatSwitchPlayer);

        var blocked = engine.Apply(new DeclareEndRoundCommand(PlayerId.P1));
        Assert.False(blocked.Succeeded);
        Assert.Equal("DEFEAT_SWITCH_REQUIRED", blocked.ErrorCode);

        var replace = engine.Apply(new SelectNextActiveAfterDefeatCommand(PlayerId.P2, 2));
        Assert.True(replace.Succeeded);
        Assert.Null(engine.State.PendingDefeatSwitchPlayer);
        Assert.Equal(2, engine.State.P2.ActiveCharacterIndex);
    }

    [Fact]
    public void EndPhase_TicksSummonsStatusesFullnessDrawsTwoAndAdvancesRound()
    {
        var engine = StartToActionPhase(RngMode.External, new StubRuleProvider());
        var p1WithSummon = engine.State.P1 with
        {
            Summons = [new SummonInstance(500, 0, CoreStatusKeys.BurningFlame, ElementType.Pyro, new CounterState(CounterKind.Usage, 1))],
            Characters =
            [
                engine.State.P1.Characters[0] with
                {
                    IsFullThisRound = true,
                    Statuses = [new StatusInstance(501, 0, CoreStatusKeys.Frozen, new CounterState(CounterKind.DurationRounds, 1))]
                },
                engine.State.P1.Characters[1],
                engine.State.P1.Characters[2]
            ]
        };
        var seeded = new MatchEngine(engine.State.WithPlayer(p1WithSummon), ruleProvider: new StubRuleProvider());

        Assert.True(seeded.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        Assert.Equal(PlayerId.P2, seeded.State.ActivePlayer);
        Assert.True(seeded.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);

        Assert.Equal(2, seeded.State.Round);
        Assert.Equal(GamePhase.RollPhase, seeded.State.Phase);
        Assert.Equal(PlayerId.P1, seeded.State.ActivePlayer);
        Assert.Empty(seeded.State.P1.Summons); // Burning Flame triggered and removed
        Assert.Equal(9, seeded.State.P2.Characters[0].Hp); // 1 Pyro DMG from Burning Flame
        Assert.False(RuleInvariants.IsCharacterFrozen(seeded.State.P1.Characters[0]));
        Assert.False(seeded.State.P1.Characters[0].IsFullThisRound);
        Assert.Equal(7, seeded.State.P1.Hand.Count); // 5 + 2 drawn
        Assert.Equal(7, seeded.State.P2.Hand.Count);
    }

    [Fact]
    public void EndPhase_AtRound15_FinishesMatchWithMaxRounds()
    {
        var engine = StartToActionPhase(RngMode.Simulated);
        var state = engine.State with { Round = GameConstants.MaxRounds };
        var lateEngine = new MatchEngine(state);

        Assert.True(lateEngine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        Assert.True(lateEngine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);

        Assert.Equal(GamePhase.Finished, lateEngine.State.Phase);
        Assert.Equal("max_rounds", lateEngine.State.EndReason);
        Assert.Null(lateEngine.State.Winner);
    }

    [Fact]
    public void UndoAndRebuild_AcrossPhase2Commands_AreIdentical()
    {
        var provider = new StubRuleProvider();
        var engine = StartToActionPhase(RngMode.External, provider);
        var tunableDie = engine.State.P1.Dice.First(d => d.Type == DiceType.Hydro);
        var handCard = engine.State.P1.Hand[0];

        Assert.True(engine.Apply(new TuneCardCommand(PlayerId.P1, handCard.InstanceId, tunableDie.DieId)).Succeeded);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        Assert.True(engine.UndoLastCommand());

        var json = JsonSerializer.Serialize<IReadOnlyList<MatchCommand>>(engine.Commands, EngineJsonDefaults.Options);
        var roundTripped = JsonSerializer.Deserialize<List<MatchCommand>>(json, EngineJsonDefaults.Options)!;
        var rebuilt = MatchEngine.RebuildFromCommands(roundTripped, provider);

        Assert.Equal(
            JsonSerializer.Serialize(engine.State, EngineJsonDefaults.Options),
            JsonSerializer.Serialize(rebuilt.State, EngineJsonDefaults.Options)
        );
    }
}
