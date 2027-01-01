using System.Text.Json;
using GitcgEngine.Commands;
using GitcgEngine.Events;
using GitcgEngine.Model;
using GitcgEngine.Serialization;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class JsonSerializationTests
{
    private static readonly DeckSetup SampleDeck = new(
        RoleCardIds: [1614, 1315, 1612],
        ActionCardIds: Enumerable.Range(332001, 30).ToArray()
    );

    [Fact]
    public void MatchCommands_AllSubtypes_RoundTripThroughJson()
    {
        var commands = new MatchCommand[]
        {
            new StartMatchCommand("current", RngMode.External, SampleDeck, SampleDeck, Seed: 7UL, InitialFirstPlayer: PlayerId.P1),
            new ResolveMulliganCommand(PlayerId.P1, [1, 2], [332004, 332001]),
            new SelectStartingCharacterCommand(PlayerId.P1, 0),
            new SubmitDiceRollCommand(PlayerId.P1, [DiceType.Pyro, DiceType.Unknown], IsReroll: true, RerollDieIds: [1]),
            new UseSkillCommand(PlayerId.P1, 1, [1, 2, 3], TargetCharacterSlotIndex: 0),
            new PlayCardCommand(PlayerId.P1, 5, [4], RevealedCardId: 332004, TargetRefs: [0]),
            new TuneCardCommand(PlayerId.P1, 6, 7, RevealedCardId: 332009),
            new SwitchCharacterCommand(PlayerId.P1, 2, [8]),
            new DeclareEndRoundCommand(PlayerId.P1),
            new SelectNextActiveAfterDefeatCommand(PlayerId.P2, 1),
            new SubmitChoiceCommand(PlayerId.P1, "choice-1", [332004]),
            new RevealHiddenCardCommand(PlayerId.P2, 31, 332004),
            new RevealHiddenDieCommand(PlayerId.P2, 2, DiceType.Hydro),
            new SupplyRngOutcomeCommand(PlayerId.P2, [332001], [DiceType.Hydro, DiceType.Omni], QueuedChoiceIndex: 0),
            new ConcedeCommand(PlayerId.P2)
        };

        var json = JsonSerializer.Serialize<IReadOnlyList<MatchCommand>>(commands, EngineJsonDefaults.Options);
        var roundTripped = JsonSerializer.Deserialize<List<MatchCommand>>(json, EngineJsonDefaults.Options);

        Assert.NotNull(roundTripped);
        Assert.Equal(commands.Length, roundTripped.Count);
        for (var i = 0; i < commands.Length; i++)
        {
            Assert.Equal(commands[i].GetType(), roundTripped[i].GetType());
        }

        Assert.Equal(JsonSerializer.Serialize(commands[0], EngineJsonDefaults.Options),
            JsonSerializer.Serialize(roundTripped[0], EngineJsonDefaults.Options));
        Assert.Equal(JsonSerializer.Serialize(commands[^1], EngineJsonDefaults.Options),
            JsonSerializer.Serialize(roundTripped[^1], EngineJsonDefaults.Options));
    }

    [Fact]
    public void MatchEvents_IncludingUnknownAndRevealed_RoundTripThroughJson()
    {
        var events = new MatchEvent[]
        {
            new MatchStartedEvent(1, 1, 0, GamePhase.Mulligan, null, "current", RngMode.External, null, PlayerId.P1, [1614, 1315, 1612], [1310, 1408, 2306]),
            new CardDrawnEvent(2, 1, 0, GamePhase.Mulligan, PlayerId.P2, 31, MaybeKnown<int>.Unknown),
            new CardRevealedEvent(3, 2, 0, GamePhase.Mulligan, PlayerId.P2, 31, 332004),
            new CardDrawnEvent(4, 2, 0, GamePhase.Mulligan, PlayerId.P1, 1, MaybeKnown<int>.Known(332001)),
            new DiceRolledEvent(5, 3, 1, GamePhase.RollPhase, PlayerId.P2, [new DieInstance(1, DiceType.Unknown), new DieInstance(2, DiceType.Omni)]),
            new DieRevealedEvent(6, 4, 1, GamePhase.RollPhase, PlayerId.P2, 1, DiceType.Cryo),
            new DamageCalculatedEvent(7, 5, 1, GamePhase.ActionPhase, PlayerId.P1, PlayerId.P2, 0, 1310, ElementType.Pyro, 3, 0, 2, 0, false, 5, 10, 5),
            new ElementalReactionTriggeredEvent(8, 5, 1, GamePhase.ActionPhase, PlayerId.P1, PlayerId.P2, 0, 1310, ReactionType.Melt, ElementType.Pyro, ElementType.Cryo),
            new MatchEndedEvent(9, 6, 1, GamePhase.Finished, PlayerId.P2, PlayerId.P1, "concede")
        };

        var json = JsonSerializer.Serialize<IReadOnlyList<MatchEvent>>(events, EngineJsonDefaults.Options);
        var roundTripped = JsonSerializer.Deserialize<List<MatchEvent>>(json, EngineJsonDefaults.Options);

        Assert.NotNull(roundTripped);
        Assert.Equal(events.Length, roundTripped.Count);

        var unknownDraw = Assert.IsType<CardDrawnEvent>(roundTripped[1]);
        Assert.False(unknownDraw.CardId.IsKnown);

        var knownDraw = Assert.IsType<CardDrawnEvent>(roundTripped[3]);
        Assert.True(knownDraw.CardId.IsKnown);
        Assert.Equal(332001, knownDraw.CardId.Value);

        var rolled = Assert.IsType<DiceRolledEvent>(roundTripped[4]);
        Assert.Equal(DiceType.Unknown, rolled.Dice[0].Type);
        Assert.Equal(DiceType.Omni, rolled.Dice[1].Type);

        var reaction = Assert.IsType<ElementalReactionTriggeredEvent>(roundTripped[7]);
        Assert.Equal(ReactionType.Melt, reaction.Reaction);
    }
}
