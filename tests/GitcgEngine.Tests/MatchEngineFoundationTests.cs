using System.Text.Json;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using GitcgEngine.Serialization;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class MatchEngineFoundationTests
{
    private static readonly DeckSetup Deck1 = new(
        RoleCardIds: [1614, 1315, 1612],
        ActionCardIds: Enumerable.Range(332001, 30).ToArray()
    );

    private static readonly DeckSetup Deck2 = new(
        RoleCardIds: [1310, 1408, 2306],
        ActionCardIds: Enumerable.Range(312001, 30).ToArray()
    );

    [Fact]
    public void StartMatch_Simulated_DrawsOpeningHandsAndTransitionsToMulligan()
    {
        var engine = new MatchEngine();
        var result = engine.Apply(new StartMatchCommand("6.x", RngMode.Simulated, Deck1, Deck2, Seed: 42UL));

        Assert.True(result.Succeeded);
        Assert.Equal(GamePhase.Mulligan, engine.State.Phase);
        Assert.Equal("6.x", engine.State.GameVersion);
        Assert.Equal(5, engine.State.P1.Hand.Count);
        Assert.Equal(25, engine.State.P1.Deck.Count);
        Assert.Equal(5, engine.State.P2.Hand.Count);
        Assert.Equal(25, engine.State.P2.Deck.Count);
        Assert.All(engine.State.P1.Hand, c => Assert.True(c.CardId.IsKnown));
        Assert.All(engine.State.P2.Hand, c => Assert.True(c.CardId.IsKnown));

        var allInstanceIds = engine.State.P1.Hand
            .Concat(engine.State.P1.Deck)
            .Concat(engine.State.P2.Hand)
            .Concat(engine.State.P2.Deck)
            .Select(c => c.InstanceId)
            .ToArray();
        Assert.Equal(60, allInstanceIds.Distinct().Count());
    }

    [Fact]
    public void StartMatch_InvalidDeck_FailsWithoutMutatingState()
    {
        var engine = new MatchEngine();
        var badDeck = new DeckSetup([1614, 1315], Enumerable.Range(332001, 30).ToArray());

        var result = engine.Apply(new StartMatchCommand("6.x", RngMode.Simulated, badDeck, Deck2, Seed: 1UL));

        Assert.False(result.Succeeded);
        Assert.Equal("INVALID_ROLE_COUNT", result.ErrorCode);
        Assert.Equal(GamePhase.Setup, engine.State.Phase);
        Assert.Empty(engine.Events);
        Assert.Empty(engine.Commands);
    }

    [Fact]
    public void FullSetupFlow_ReachesRollPhaseRoundOne()
    {
        var engine = new MatchEngine();
        Assert.True(engine.Apply(new StartMatchCommand("6.x", RngMode.Simulated, Deck1, Deck2, Seed: 99UL, InitialFirstPlayer: PlayerId.P1)).Succeeded);

        var p1Replace = engine.State.P1.Hand.Take(2).Select(c => c.InstanceId).ToArray();
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, p1Replace)).Succeeded);
        Assert.Equal(GamePhase.Mulligan, engine.State.Phase);
        Assert.Equal(5, engine.State.P1.Hand.Count);

        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);
        Assert.Equal(GamePhase.SelectStartingCharacter, engine.State.Phase);

        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P1, 1)).Succeeded);
        Assert.Equal(GamePhase.SelectStartingCharacter, engine.State.Phase);

        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P2, 0)).Succeeded);
        Assert.Equal(GamePhase.RollPhase, engine.State.Phase);
        Assert.Equal(1, engine.State.Round);
        Assert.Equal(1, engine.State.P1.ActiveCharacterIndex);
        Assert.Equal(0, engine.State.P2.ActiveCharacterIndex);
    }

    [Fact]
    public void ExternalMode_UnknownHandCard_RevealsRetrospectivelyWithoutChangingSlotIdentity()
    {
        var engine = new MatchEngine();
        Assert.True(engine.Apply(new StartMatchCommand("6.x", RngMode.External, Deck1, Deck2, InitialFirstPlayer: PlayerId.P1)).Succeeded);

        Assert.All(engine.State.P2.Hand, c => Assert.False(c.CardId.IsKnown));
        var targetSlot = engine.State.P2.Hand[2];
        var originalOrder = engine.State.P2.Hand.Select(c => c.InstanceId).ToArray();

        var reveal = engine.Apply(new RevealHiddenCardCommand(PlayerId.P2, targetSlot.InstanceId, 332004));
        Assert.True(reveal.Succeeded);
        Assert.Equal(originalOrder, engine.State.P2.Hand.Select(c => c.InstanceId).ToArray());
        Assert.Equal(MaybeKnown<int>.Known(332004), engine.State.P2.Hand[2].CardId);
        Assert.Contains(reveal.EmittedEvents, e => e is CardRevealedEvent cr && cr.CardInstanceId == targetSlot.InstanceId && cr.CardId == 332004);

        // Idempotent same-value reveal succeeds with no duplicate event
        var sameReveal = engine.Apply(new RevealHiddenCardCommand(PlayerId.P2, targetSlot.InstanceId, 332004));
        Assert.True(sameReveal.Succeeded);
        Assert.Empty(sameReveal.EmittedEvents);

        // Conflicting value fails cleanly
        var conflict = engine.Apply(new RevealHiddenCardCommand(PlayerId.P2, targetSlot.InstanceId, 332009));
        Assert.False(conflict.Succeeded);
        Assert.Equal("REVEAL_CONFLICT", conflict.ErrorCode);
        Assert.Equal(MaybeKnown<int>.Known(332004), engine.State.P2.Hand[2].CardId);
    }

    [Fact]
    public void Concede_FinishesMatchAndSetsOpponentAsWinner()
    {
        var engine = new MatchEngine();
        Assert.True(engine.Apply(new StartMatchCommand("6.x", RngMode.Simulated, Deck1, Deck2, Seed: 7UL)).Succeeded);

        var result = engine.Apply(new ConcedeCommand(PlayerId.P1));
        Assert.True(result.Succeeded);
        Assert.Equal(GamePhase.Finished, engine.State.Phase);
        Assert.Equal(PlayerId.P2, engine.State.Winner);
        Assert.Equal("concede", engine.State.EndReason);
        Assert.Contains(result.EmittedEvents, e => e is MatchEndedEvent me && me.Winner == PlayerId.P2);

        var afterEnd = engine.Apply(new ConcedeCommand(PlayerId.P2));
        Assert.False(afterEnd.Succeeded);
        Assert.Equal("MATCH_ALREADY_FINISHED", afterEnd.ErrorCode);
    }

    [Fact]
    public void UndoAndRebuildFromJson_ProduceIdenticalStateAndEvents()
    {
        var engine = new MatchEngine();
        Assert.True(engine.Apply(new StartMatchCommand("6.x", RngMode.Simulated, Deck1, Deck2, Seed: 2027UL, InitialFirstPlayer: PlayerId.P2)).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [engine.State.P2.Hand[0].InstanceId])).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P1, 2)).Succeeded);

        Assert.True(engine.UndoLastCommand());

        var json = JsonSerializer.Serialize<IReadOnlyList<MatchCommand>>(engine.Commands, EngineJsonDefaults.Options);
        var deserialized = JsonSerializer.Deserialize<List<MatchCommand>>(json, EngineJsonDefaults.Options)!;
        var rebuilt = MatchEngine.RebuildFromCommands(deserialized);

        Assert.Equal(
            JsonSerializer.Serialize(engine.State, EngineJsonDefaults.Options),
            JsonSerializer.Serialize(rebuilt.State, EngineJsonDefaults.Options)
        );
        Assert.Equal(
            JsonSerializer.Serialize<IReadOnlyList<MatchEvent>>(engine.Events, EngineJsonDefaults.Options),
            JsonSerializer.Serialize<IReadOnlyList<MatchEvent>>(rebuilt.Events, EngineJsonDefaults.Options)
        );
    }

    [Fact]
    public void UndoAndRedo_RoundTripAndClearsRedoOnNewCommand()
    {
        var engine = new MatchEngine();
        Assert.False(engine.CanUndo);
        Assert.False(engine.CanRedo);
        Assert.False(engine.UndoLastCommand());
        Assert.False(engine.RedoLastCommand());

        Assert.True(engine.Apply(new StartMatchCommand("6.x", RngMode.Simulated, Deck1, Deck2, Seed: 2027UL, InitialFirstPlayer: PlayerId.P2)).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);

        var expectedState = JsonSerializer.Serialize(engine.State, EngineJsonDefaults.Options);
        var expectedEvents = JsonSerializer.Serialize<IReadOnlyList<MatchEvent>>(engine.Events, EngineJsonDefaults.Options);

        Assert.True(engine.CanUndo);
        Assert.False(engine.CanRedo);

        Assert.True(engine.UndoLastCommand());
        Assert.True(engine.UndoLastCommand());
        Assert.True(engine.UndoLastCommand());
        Assert.Equal(GamePhase.Setup, engine.State.Phase);
        Assert.False(engine.CanUndo);
        Assert.True(engine.CanRedo);

        Assert.True(engine.RedoLastCommand());
        Assert.True(engine.RedoLastCommand());
        Assert.True(engine.RedoLastCommand());
        Assert.False(engine.CanRedo);
        Assert.Equal(expectedState, JsonSerializer.Serialize(engine.State, EngineJsonDefaults.Options));
        Assert.Equal(expectedEvents, JsonSerializer.Serialize<IReadOnlyList<MatchEvent>>(engine.Events, EngineJsonDefaults.Options));

        // Applying a new command after undo clears the redo stack
        Assert.True(engine.UndoLastCommand());
        Assert.True(engine.CanRedo);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [engine.State.P1.Hand[0].InstanceId])).Succeeded);
        Assert.False(engine.CanRedo);
        Assert.False(engine.RedoLastCommand());
    }

    [Fact]
    public void RestoreRedoStack_PreservesUndoRedoOrderAcrossRebuild()
    {
        var engine = new MatchEngine();
        Assert.True(engine.Apply(new StartMatchCommand("6.x", RngMode.Simulated, Deck1, Deck2, Seed: 11UL, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);

        var finalState = JsonSerializer.Serialize(engine.State, EngineJsonDefaults.Options);
        Assert.True(engine.UndoLastCommand());
        Assert.True(engine.UndoLastCommand());

        var savedCommands = engine.Commands.ToArray();
        var savedRedo = engine.RedoCommands.ToArray();
        Assert.Equal(2, savedRedo.Length);

        var restored = MatchEngine.RebuildFromCommands(savedCommands);
        restored.RestoreRedoStack(savedRedo);

        Assert.True(restored.CanRedo);
        Assert.True(restored.RedoLastCommand());
        Assert.True(restored.RedoLastCommand());
        Assert.False(restored.CanRedo);
        Assert.Equal(finalState, JsonSerializer.Serialize(restored.State, EngineJsonDefaults.Options));
    }

    [Fact]
    public void RollPhaseCommand_InvalidDieCount_ReturnsStructuredErrorWithoutMutation()
    {
        var engine = new MatchEngine();
        Assert.True(engine.Apply(new StartMatchCommand("6.x", RngMode.Simulated, Deck1, Deck2, Seed: 5UL)).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P1, 0)).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P2, 0)).Succeeded);

        var eventCountBefore = engine.Events.Count;
        var diceResult = engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [DiceType.Pyro]));
        Assert.False(diceResult.Succeeded);
        Assert.Equal("INVALID_DICE_COUNT", diceResult.ErrorCode);
        Assert.Equal(eventCountBefore, engine.Events.Count);

        var skillWrongPhase = engine.Apply(new UseSkillCommand(PlayerId.P1, 0, []));
        Assert.False(skillWrongPhase.Succeeded);
        Assert.Equal("INVALID_PHASE", skillWrongPhase.ErrorCode);
    }

    [Fact]
    public void ExternalMode_SupplyRngOutcome_QueuesDrawsForSubsequentMulligan()
    {
        var engine = new MatchEngine();
        Assert.True(engine.Apply(new StartMatchCommand("6.x", RngMode.External, Deck1, Deck2, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new SupplyRngOutcomeCommand(PlayerId.P1, QueuedDrawCardIds: [332004])).Succeeded);

        var firstHandId = engine.State.P1.Hand[0].InstanceId;
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [firstHandId])).Succeeded);

        Assert.Contains(engine.State.P1.Hand, c => c.CardId == MaybeKnown<int>.Known(332004));
        Assert.Equal(5, engine.State.P1.Hand.Count);
    }

    [Fact]
    public void ExternalMode_UnknownDie_RevealsAndRejectsConflicts()
    {
        var baseState = GameState.Empty("6.x", RngMode.External);
        var p2 = baseState.P2 with
        {
            Dice = [new DieInstance(1, DiceType.Unknown), new DieInstance(2, DiceType.Pyro)]
        };
        var state = baseState with { Phase = GamePhase.RollPhase, Round = 1, P2 = p2 };
        var engine = new MatchEngine(state);

        var ok = engine.Apply(new RevealHiddenDieCommand(PlayerId.P2, 1, DiceType.Cryo));
        Assert.True(ok.Succeeded);
        Assert.Equal(DiceType.Cryo, engine.State.P2.Dice[0].Type);
        Assert.Contains(ok.EmittedEvents, e => e is DieRevealedEvent dr && dr.DieId == 1 && dr.ActualType == DiceType.Cryo);

        var idempotent = engine.Apply(new RevealHiddenDieCommand(PlayerId.P2, 1, DiceType.Cryo));
        Assert.True(idempotent.Succeeded);
        Assert.Empty(idempotent.EmittedEvents);

        var conflict = engine.Apply(new RevealHiddenDieCommand(PlayerId.P2, 2, DiceType.Hydro));
        Assert.False(conflict.Succeeded);
        Assert.Equal("REVEAL_CONFLICT", conflict.ErrorCode);
        Assert.Equal(DiceType.Pyro, engine.State.P2.Dice[1].Type);

        var unknownArg = engine.Apply(new RevealHiddenDieCommand(PlayerId.P2, 1, DiceType.Unknown));
        Assert.False(unknownArg.Succeeded);
        Assert.Equal("INVALID_DIE_TYPE", unknownArg.ErrorCode);

        var missing = engine.Apply(new RevealHiddenDieCommand(PlayerId.P2, 99, DiceType.Hydro));
        Assert.False(missing.Succeeded);
        Assert.Equal("DIE_NOT_FOUND", missing.ErrorCode);
    }

    [Fact]
    public void SimulatedMode_Mulligan_SkipsReturnedCardIdsIncludingDuplicates()
    {
        var baseState = GameState.Empty("6.x", RngMode.Simulated);
        var p1 = baseState.P1 with
        {
            Hand =
            [
                new CardInstance(1, MaybeKnown<int>.Known(332060)),
                new CardInstance(2, MaybeKnown<int>.Known(332004)),
                new CardInstance(3, MaybeKnown<int>.Known(332001)),
                new CardInstance(4, MaybeKnown<int>.Known(332002)),
                new CardInstance(5, MaybeKnown<int>.Known(332006))
            ],
            Deck =
            [
                new CardInstance(10, MaybeKnown<int>.Known(332060)), // duplicate copy at top of deck
                new CardInstance(11, MaybeKnown<int>.Known(332024))  // distinct card below it
            ]
        };
        var state = baseState with { Phase = GamePhase.Mulligan, Round = 0, P1 = p1 };
        var engine = new MatchEngine(state, rng: new InsertAtTopRng());

        // Returning card #1 (332060) inserts it at index 0; replacement draw must skip both #1 and #10 (332060) and draw #11 (332024).
        var res = engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [1]));
        Assert.True(res.Succeeded);
        Assert.Equal(5, engine.State.P1.Hand.Count);
        Assert.Contains(engine.State.P1.Hand, c => c.InstanceId == 11 && c.CardId == MaybeKnown<int>.Known(332024));
        Assert.DoesNotContain(engine.State.P1.Hand, c => c.CardId == MaybeKnown<int>.Known(332060));
        Assert.Equal(2, engine.State.P1.Deck.Count);
    }

    [Fact]
    public void SimulatedMode_Mulligan_FallsBackWhenOnlyReturnedCardIdsRemain()
    {
        var baseState = GameState.Empty("6.x", RngMode.Simulated);
        var p1 = baseState.P1 with
        {
            Hand =
            [
                new CardInstance(1, MaybeKnown<int>.Known(332060)),
                new CardInstance(2, MaybeKnown<int>.Known(332004)),
                new CardInstance(3, MaybeKnown<int>.Known(332001)),
                new CardInstance(4, MaybeKnown<int>.Known(332002)),
                new CardInstance(5, MaybeKnown<int>.Known(332006))
            ],
            Deck =
            [
                new CardInstance(10, MaybeKnown<int>.Known(332060))
            ]
        };
        var state = baseState with { Phase = GamePhase.Mulligan, Round = 0, P1 = p1 };
        var engine = new MatchEngine(state, rng: new InsertAtTopRng());

        var res = engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [1]));
        Assert.True(res.Succeeded);
        Assert.Equal(5, engine.State.P1.Hand.Count);
        Assert.Single(engine.State.P1.Deck);
    }

    private sealed class InsertAtTopRng : GitcgEngine.Rng.IMatchRng
    {
        public RngMode Mode => RngMode.Simulated;
        public IReadOnlyList<DiceType> RollDice(PlayerId player, int count) => Enumerable.Repeat(DiceType.Omni, count).ToArray();
        public MaybeKnown<int> NextDrawCardId(PlayerId player) => MaybeKnown<int>.Unknown;
        public int? ChooseIndex(string reason, int exclusiveMax) => 0;
        public void Shuffle<T>(IList<T> items) { }
    }
}
