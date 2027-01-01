using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Model;
using GitcgEngine.Serialization;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class GoldenReplayTests
{
    private static readonly DeckSetup Deck1 = new(
        RoleCardIds: [1104, 1402, 2602], // Chongyun, Razor, Azhdaha
        ActionCardIds: Enumerable.Repeat(332004, 30).ToArray() // Strategize
    );

    private static readonly DeckSetup Deck2 = new(
        RoleCardIds: [1310, 1408, 2306], // Lyney, Yae Miko, Goldflame Qucusaur Tyrant
        ActionCardIds: Enumerable.Repeat(332001, 30).ToArray() // Bestest Travel Companion
    );

    [Fact]
    public void GoldenReplay_MultiRoundMeltAndStaples_RebuildsIdenticallyFromJson()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = new MatchEngine(registry);

        // Setup
        Assert.True(engine.Apply(new StartMatchCommand("current", RngMode.External, Deck1, Deck2, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P1, 0)).Succeeded); // Chongyun
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P2, 0)).Succeeded); // Lyney

        // Round 1 Rolls (P1 has Cryo, P2 has Pyro)
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1,
            [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Hydro, DiceType.Geo, DiceType.Omni, DiceType.Pyro])).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [], IsReroll: true, RerollDieIds: [])).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2,
            [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Unknown, DiceType.Unknown, DiceType.Omni, DiceType.Hydro, DiceType.Cryo])).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: true, RerollDieIds: [])).Succeeded);

        // P1 reveals hidden card in hand as Strategize and plays it (draws 2 unknown)
        var p1Card = engine.State.P1.Hand[0];
        Assert.True(engine.Apply(new RevealHiddenCardCommand(PlayerId.P1, p1Card.InstanceId, 332004)).Succeeded);
        var p1Hydro = engine.State.P1.Dice.First(d => d.Type == DiceType.Hydro);
        Assert.True(engine.Apply(new PlayCardCommand(PlayerId.P1, p1Card.InstanceId, [p1Hydro.DieId])).Succeeded);

        // P1 Chongyun Skill 1 -> 3 Cryo DMG + Cryo aura on Lyney + Chonghua Frost Field
        var p1Cryos = engine.State.P1.Dice.Where(d => d.Type == DiceType.Cryo).Take(3).Select(d => d.DieId).ToArray();
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, p1Cryos)).Succeeded);
        Assert.Equal(7, engine.State.P2.Characters[0].Hp);
        Assert.Equal([ElementType.Cryo], engine.State.P2.Characters[0].AppliedElements);

        // P2 reveals an unknown die retrospectively
        var p2UnknownDie = engine.State.P2.Dice.First(d => d.Type == DiceType.Unknown);
        Assert.True(engine.Apply(new RevealHiddenDieCommand(PlayerId.P2, p2UnknownDie.DieId, DiceType.Electro)).Succeeded);

        // P2 Lyney Skill 1 -> 3 Pyro DMG to Chongyun + Grin-Malkin Hat summon
        var p2Pyros = engine.State.P2.Dice.Where(d => d.Type == DiceType.Pyro).Take(3).Select(d => d.DieId).ToArray();
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P2, 1, p2Pyros)).Succeeded);
        Assert.Equal(8, engine.State.P1.Characters[0].Hp); // Chongyun 11 - 3

        // End Round 1 -> triggers Round 2 RollPhase
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new DeclareEndRoundCommand(PlayerId.P2)).Succeeded);
        Assert.Equal(2, engine.State.Round);
        Assert.Equal(GamePhase.RollPhase, engine.State.Phase);

        // Round 2 Roll -> P1 Cryo hits P2 Pyro = Melt (+2)!
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1,
            [DiceType.Cryo, DiceType.Cryo, DiceType.Cryo, DiceType.Omni, DiceType.Geo, DiceType.Geo, DiceType.Hydro, DiceType.Pyro])).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [], IsReroll: true, RerollDieIds: [])).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2,
            [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Electro, DiceType.Electro, DiceType.Omni, DiceType.Hydro, DiceType.Cryo])).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: true, RerollDieIds: [])).Succeeded);

        // P1 Chongyun hits P2 Lyney with Skill 1 again
        var r2Cryos = engine.State.P1.Dice.Where(d => d.Type == DiceType.Cryo).Take(3).Select(d => d.DieId).ToArray();
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, r2Cryos)).Succeeded);
        Assert.Equal(4, engine.State.P2.Characters[0].Hp); // 7 - 3

        // Export transcript, serialize, deserialize, rebuild, and assert 100% parity
        var exported = MatchTranscriptSerializer.FromEngine(engine, new MatchTranscriptMetadata(Title: "Golden Replay R1-R2"));
        var json = MatchTranscriptSerializer.Serialize(exported);
        var loaded = MatchTranscriptSerializer.Deserialize(json);
        var rebuilt = MatchEngine.RebuildFromCommands(loaded.Commands, registry);
        var rebuiltDoc = MatchTranscriptSerializer.FromEngine(rebuilt, new MatchTranscriptMetadata(Title: "Golden Replay R1-R2"));

        Assert.Equal(exported.CompactNotation, rebuiltDoc.CompactNotation);
        Assert.Equal(exported.Events.Count, rebuiltDoc.Events.Count);
        Assert.Contains("REVEAL#", exported.CompactNotation);
        Assert.Contains("REVEAL_DIE#", exported.CompactNotation);
        Assert.Contains("PLAY#332004", exported.CompactNotation);
        Assert.Contains("R2.START first:P1", exported.CompactNotation);
        Assert.True(CompactNotationFormatter.TryParse(exported.CompactNotation, out var parsed, out var errors));
        Assert.Empty(errors);
        Assert.NotNull(parsed);
    }

    [Fact]
    public void GoldenReplay_SimulatedMavuikaChoice_RebuildsDeterministically()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = new MatchEngine(registry);
        var d1 = new DeckSetup([1315, 1614, 1612], Enumerable.Repeat(332004, 30).ToArray());
        var d2 = new DeckSetup([1310, 1408, 2306], Enumerable.Repeat(332001, 30).ToArray());

        Assert.True(engine.Apply(new StartMatchCommand("current", RngMode.Simulated, d1, d2, Seed: 777UL, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P1, [])).Succeeded);
        Assert.True(engine.Apply(new ResolveMulliganCommand(PlayerId.P2, [])).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P1, 0)).Succeeded);
        Assert.True(engine.Apply(new SelectStartingCharacterCommand(PlayerId.P2, 0)).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1,
            [DiceType.Pyro, DiceType.Pyro, DiceType.Pyro, DiceType.Omni, DiceType.Omni, DiceType.Hydro, DiceType.Cryo, DiceType.Geo])).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P1, [], IsReroll: true, RerollDieIds: [])).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: false)).Succeeded);
        Assert.True(engine.Apply(new SubmitDiceRollCommand(PlayerId.P2, [], IsReroll: true, RerollDieIds: [])).Succeeded);

        var pyros = engine.State.P1.Dice.Where(d => d.Type == DiceType.Pyro).Take(3).Select(d => d.DieId).ToArray();
        Assert.True(engine.Apply(new UseSkillCommand(PlayerId.P1, 1, pyros)).Succeeded);
        Assert.NotNull(engine.State.PendingChoice);
        Assert.True(engine.Apply(new SubmitChoiceCommand(PlayerId.P1, engine.State.PendingChoice!.ChoiceId, [2])).Succeeded);
        Assert.True(engine.Apply(new ConcedeCommand(PlayerId.P2)).Succeeded);

        var doc = MatchTranscriptSerializer.FromEngine(engine);
        var loaded = MatchTranscriptSerializer.Deserialize(MatchTranscriptSerializer.Serialize(doc));
        var rebuilt = MatchEngine.RebuildFromCommands(loaded.Commands, registry);
        Assert.Equal(doc.CompactNotation, MatchTranscriptSerializer.FromEngine(rebuilt).CompactNotation);
        Assert.Contains("CHOICE_REQ", doc.CompactNotation);
        Assert.Contains("CHOICE ", doc.CompactNotation);
        Assert.Contains("RESULT WIN:P1 [concede]", doc.CompactNotation);
    }
}
