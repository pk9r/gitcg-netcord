using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class BoardCapsAndChoiceTests
{
    private sealed class CardPackStub : IMatchRuleProvider
    {
        public ActionCardExecutionSpec? GetActionCard(int cardId) => cardId switch
        {
            333003 => new ActionCardExecutionSpec(ActionCardType.Food, DiceCost.Zero),
            330012 => new ActionCardExecutionSpec(ActionCardType.ArcaneLegend, DiceCost.Zero),
            332004 => new ActionCardExecutionSpec(ActionCardType.Event, DiceCost.Zero, Resolve: ctx =>
            {
                ctx.State = ctx.State with
                {
                    PendingChoice = new PendingChoice("pick-1", ctx.Player, ChoiceKind.CardFromOptions, 1, 1, [101, 102, 103], "test_pick")
                };
                ctx.Emit(seq => new ChoiceRequestedEvent(seq, ctx.CommandSeq, ctx.State.Round, ctx.State.Phase, ctx.Player, ctx.State.PendingChoice!, ctx.TimestampUtc));
            }),
            _ => null
        };

        public void ResolveChoice(RuleExecutionContext context, PendingChoice choice, IReadOnlyList<int> selectedOptionIds)
        {
            context.Emit(seq => new EffectTriggeredEvent(seq, context.CommandSeq, context.State.Round, context.State.Phase, context.Player, 332004, "choice", $"picked:{selectedOptionIds[0]}", context.TimestampUtc));
        }
    }

    private static MatchEngine CreateActionEngineWithKnownHand(int[] p1HandCardIds, IMatchRuleProvider? provider = null)
    {
        var baseState = GameState.Empty("6.x", RngMode.Simulated, 1UL);
        var hand = p1HandCardIds.Select((id, i) => new CardInstance(i + 1, MaybeKnown<int>.Known(id))).ToArray();
        var p1 = baseState.P1 with
        {
            ActiveCharacterIndex = 0,
            Characters = [CharacterState.CreateInitial(0, 1614), CharacterState.CreateInitial(1, 1315), CharacterState.CreateInitial(2, 1612)],
            Hand = hand
        };
        var p2 = baseState.P2 with
        {
            ActiveCharacterIndex = 0,
            Characters = [CharacterState.CreateInitial(0, 1310), CharacterState.CreateInitial(1, 1408), CharacterState.CreateInitial(2, 2306)]
        };
        return new MatchEngine(
            baseState with { Round = 1, Phase = GamePhase.ActionPhase, ActivePlayer = PlayerId.P1, P1 = p1, P2 = p2, NextInstanceId = 100 },
            ruleProvider: provider
        );
    }

    [Fact]
    public void HandCap_OverdrawBeyondTen_BurnsToDiscard()
    {
        var state = GameState.Empty("6.x", RngMode.Simulated, 1UL);
        var tenCards = Enumerable.Range(1, 10).Select(i => new CardInstance(i, MaybeKnown<int>.Known(332000 + i))).ToArray();
        state = state.WithPlayer(state.P1 with { Hand = tenCards });
        var events = new List<MatchEvent>();

        var next = RuleInvariants.AddCardToHand(state, PlayerId.P1, new CardInstance(11, MaybeKnown<int>.Known(332099)), 1, null, events, out var burned);

        Assert.True(burned);
        Assert.Equal(10, next.P1.Hand.Count);
        Assert.Single(next.P1.DiscardPile);
        Assert.Contains(events, e => e is CardDrawnEvent cd && cd.OverdrawnBurned && cd.CardInstanceId == 11);
    }

    [Fact]
    public void SummonAndSupportCaps_NeverExceedFour()
    {
        var state = GameState.Empty("6.x", RngMode.Simulated, 1UL);
        var events = new List<MatchEvent>();

        for (var i = 1; i <= 4; i++)
        {
            Assert.True(RuleInvariants.TryAddOrRefreshSummon(state, PlayerId.P1, i, $"s{i}", ElementType.Pyro, new CounterState(CounterKind.Usage, 2), 4, 1, null, events, out state));
            Assert.True(RuleInvariants.TryAddSupport(state, PlayerId.P1, i, $"sup{i}", new CounterState(CounterKind.Usage, 2), 1, null, events, out state));
        }

        Assert.False(RuleInvariants.TryAddOrRefreshSummon(state, PlayerId.P1, 5, "s5", ElementType.Hydro, new CounterState(CounterKind.Usage, 2), 4, 1, null, events, out state));
        Assert.False(RuleInvariants.TryAddSupport(state, PlayerId.P1, 5, "sup5", new CounterState(CounterKind.Usage, 2), 1, null, events, out state));

        // Refreshing existing summon succeeds without exceeding cap 4
        Assert.True(RuleInvariants.TryAddOrRefreshSummon(state, PlayerId.P1, 1, "s1", ElementType.Pyro, new CounterState(CounterKind.Usage, 1), 4, 1, null, events, out state));

        Assert.Equal(4, state.P1.Summons.Count);
        Assert.Equal(3, state.P1.Summons[0].Counter?.Value);
        Assert.Equal(4, state.P1.Supports.Count);
    }

    [Fact]
    public void FoodFullness_And_ArcaneLegend_AreEnforced()
    {
        var engine = CreateActionEngineWithKnownHand([333003, 333003, 330012, 330012], new CardPackStub());

        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 1, [], TargetRefs: [0])).Succeeded);
        var secondFood = engine.Apply(new PlayCardCommand(PlayerId.P1, 2, [], TargetRefs: [0]));
        Assert.False(secondFood.Succeeded);
        Assert.Equal("CHARACTER_FULL", secondFood.ErrorCode);

        // Playing food on standby slot 1 still works
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 2, [], TargetRefs: [1])).Succeeded);

        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 3, [])).Succeeded);
        var secondArcane = engine.Apply(new PlayCardCommand(PlayerId.P1, 4, []));
        Assert.False(secondArcane.Succeeded);
        Assert.Equal("ARCANE_LEGEND_ALREADY_USED", secondArcane.ErrorCode);
    }

    [Fact]
    public void PendingChoice_BlocksUnrelatedActionsUntilResolved()
    {
        var engine = CreateActionEngineWithKnownHand([332004], new CardPackStub());

        var play = engine.Apply(new PlayCardCommand(PlayerId.P1, 1, []));
        Assert.True(play.Succeeded);
        Assert.NotNull(engine.State.PendingChoice);

        var blocked = engine.Apply(new DeclareEndRoundCommand(PlayerId.P1));
        Assert.False(blocked.Succeeded);
        Assert.Equal("PENDING_CHOICE_ACTIVE", blocked.ErrorCode);

        var invalidOpt = engine.Apply(new SubmitChoiceCommand(PlayerId.P1, "pick-1", [999]));
        Assert.False(invalidOpt.Succeeded);
        Assert.Equal("INVALID_CHOICE_OPTION", invalidOpt.ErrorCode);

        var resolved = engine.Apply(new SubmitChoiceCommand(PlayerId.P1, "pick-1", [102]));
        Assert.True(resolved.Succeeded);
        Assert.Null(engine.State.PendingChoice);
        Assert.Contains(resolved.EmittedEvents, e => e is EffectTriggeredEvent eff && eff.EffectKey == "picked:102");
    }

    [Fact]
    public void PreparedSkill_And_TriggerBusPriority_WorkDeterministically()
    {
        var state = GameState.Empty("6.x", RngMode.Simulated, 1UL);
        state = state.WithPlayer(state.P1 with { Characters = [CharacterState.CreateInitial(0, 1310)] });
        state = RuleInvariants.SetPreparedSkill(state, PlayerId.P1, 0, new PreparedSkillState(1310, 1, 2, "prep_shot"));

        state = RuleInvariants.TickPreparedSkill(state, PlayerId.P1, 0, out var ready1, out _);
        Assert.False(ready1);
        Assert.Equal(1, state.P1.Characters[0].PreparedSkill?.RemainingTurns);

        state = RuleInvariants.TickPreparedSkill(state, PlayerId.P1, 0, out var ready2, out var triggered);
        Assert.True(ready2);
        Assert.Equal("prep_shot", triggered?.SkillKey);
        Assert.Null(state.P1.Characters[0].PreparedSkill);

        var order = new List<string>();
        var bus = new TriggerBus();
        bus.Register(TriggerHook.OnRoundStart, "late", _ => order.Add("late"), priority: 200);
        bus.Register(TriggerHook.OnRoundStart, "early", _ => order.Add("early"), priority: 50);
        bus.Register(TriggerHook.OnRoundStart, "early2", _ => order.Add("early2"), priority: 50);
        bus.Fire(new TriggerContext { Hook = TriggerHook.OnRoundStart, State = state, EmittedEvents = [], CommandSeq = 1 });
        Assert.Equal(["early", "early2", "late"], order);
    }
}
