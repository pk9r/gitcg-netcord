using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class DiceSortingTests
{
    [Fact]
    public void RollPhase_InitialRoll_SortsOmniFirst_CountDesc_ActiveElement_UnknownLast()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var deck = new DeckSetup([1310, 1402, 2602], Enumerable.Repeat(332004, 30).ToArray()); // Active: Lyney (Pyro), teammates: Electro, Geo
        var engine = new MatchEngine(registry);

        Assert.True(engine.Apply(new StartMatchCommand(MvpCurrentPack.Version, RngMode.External, deck, deck, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P1, 0)).Succeeded); // Lyney (Pyro)
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P2, 0)).Succeeded);

        // Unsorted roll with Omni, Unknown, 2 Electro, 2 Pyro, 1 Anemo, 1 Geo
        var unsorted = new[]
        {
            DiceType.Anemo, DiceType.Unknown, DiceType.Electro, DiceType.Omni,
            DiceType.Geo, DiceType.Pyro, DiceType.Electro, DiceType.Pyro
        };
        var rollRes = engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, unsorted));
        Assert.True(rollRes.Succeeded);

        // Expected: Omni -> 2 Pyro (active tie-break!) -> 2 Electro (teammate) -> 1 Geo (teammate) -> 1 Anemo (other) -> Unknown
        var expected = new[]
        {
            DiceType.Omni,
            DiceType.Pyro, DiceType.Pyro,
            DiceType.Electro, DiceType.Electro,
            DiceType.Geo,
            DiceType.Anemo,
            DiceType.Unknown
        };
        Assert.Equal(expected, engine.State.P1.Dice.Select(d => d.Type).ToArray());
    }

    [Fact]
    public void Reroll_And_Reveal_ReSortDiceDeterministically()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var deck = new DeckSetup([1104, 1402, 2602], Enumerable.Repeat(332004, 30).ToArray()); // Active: Chongyun (Cryo)
        var engine = new MatchEngine(registry);

        Assert.True(engine.Apply(new StartMatchCommand(MvpCurrentPack.Version, RngMode.External, deck, deck, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P1, 0)).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P2, 0)).Succeeded);

        var initial = Enumerable.Repeat(DiceType.Dendro, 8).ToArray();
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, initial)).Succeeded);

        // Reroll last 2 dice into Omni and Unknown
        var rerollIds = new[] { engine.State.P1.Dice[6].DieId, engine.State.P1.Dice[7].DieId };
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [DiceType.Unknown, DiceType.Omni], IsReroll: true, RerollDieIds: rerollIds)).Succeeded);

        Assert.Equal(DiceType.Omni, engine.State.P1.Dice[0].Type);
        Assert.Equal(DiceType.Unknown, engine.State.P1.Dice[^1].Type);

        // Reveal the Unknown die as Cryo -> sorts ahead of other singletons (right after 6 Dendro)
        var unknownId = engine.State.P1.Dice[^1].DieId;
        Assert.True(engine.Apply(new RevealHiddenDieCommand(PlayerId.P1, unknownId, DiceType.Cryo)).Succeeded);
        Assert.Equal(DiceType.Omni, engine.State.P1.Dice[0].Type);
        Assert.Equal(DiceType.Cryo, engine.State.P1.Dice[7].Type);
    }

    [Fact]
    public void TuneAndGenerateDice_KeepDiceSorted()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var baseState = GameState.Empty(MvpCurrentPack.Version, RngMode.External);
        var p1 = baseState.P1 with
        {
            ActiveCharacterIndex = 0,
            Characters = [CharacterState.CreateInitial(0, 1104), CharacterState.CreateInitial(1, 1402), CharacterState.CreateInitial(2, 2602)],
            Hand = [new CardInstance(1, MaybeKnown<int>.Known(332004)), new CardInstance(2, MaybeKnown<int>.Known(332001))],
            Dice =
            [
                new DieInstance(10, DiceType.Pyro),
                new DieInstance(11, DiceType.Dendro),
                new DieInstance(12, DiceType.Anemo)
            ]
        };
        var p2 = baseState.P2 with
        {
            ActiveCharacterIndex = 0,
            Characters = [CharacterState.CreateInitial(0, 1310), CharacterState.CreateInitial(1, 1408), CharacterState.CreateInitial(2, 2306)]
        };

        var engine = new MatchEngine(
            baseState with { Round = 1, Phase = GamePhase.ActionPhase, ActivePlayer = PlayerId.P1, P1 = p1, P2 = p2, NextInstanceId = 50 },
            ruleProvider: registry
        );

        // Tune Anemo die (12) to Cryo (active Chongyun) -> Cryo moves to front!
        Assert.True(engine.Apply(new TuneCardCommand(PlayerId.P1, 1, 12)).Succeeded);
        Assert.Equal(DiceType.Cryo, engine.State.P1.Dice[0].Type);

        // Play Bestest Travel Companion (spend Pyro + Dendro -> +2 Omni)
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, 2, [10, 11])).Succeeded);
        Assert.Equal([DiceType.Omni, DiceType.Omni, DiceType.Cryo], engine.State.P1.Dice.Select(d => d.Type).ToArray());
    }
}
