using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using GitcgEngine.Serialization;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.MatchRecorder;

public sealed class MatchRecordMapperAndLocalizationTests
{
    [Fact]
    public void Mapper_PreservesIndexedFieldsAndRebuildsDocument()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = new MatchEngine(registry);
        var d1 = new DeckSetup([1104, 1402, 2602], Enumerable.Repeat(332004, 30).ToArray());
        var d2 = new DeckSetup([1310, 1408, 2306], Enumerable.Repeat(332001, 30).ToArray());

        Assert.True(engine.Apply(new StartMatchCommand("current", RngMode.Simulated, d1, d2, Seed: 7UL, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new ConcedeCommand(PlayerId.P2)).Succeeded);

        var doc = MatchTranscriptSerializer.FromEngine(engine, new MatchTranscriptMetadata(Title: "Demo", Player1Name: "A", Player2Name: "B"));
        var (record, events) = MatchRecordMapper.ToEntities(doc);

        Assert.Equal("Demo", record.Title);
        Assert.Equal("Completed", record.Status);
        Assert.Equal("P1", record.WinnerSide);
        Assert.Equal(doc.Events.Count, events.Count);

        var rxEvent = new ElementalReactionTriggeredEvent(99, 10, 1, GamePhase.ActionPhase, PlayerId.P1, PlayerId.P2, 0, 1310, ReactionType.Melt, ElementType.Pyro, ElementType.Cryo);
        var mappedRx = MatchRecordMapper.ToEventEntity(rxEvent);
        Assert.Equal("Melt", mappedRx.ReactionType);
        Assert.Equal(1310, mappedRx.TargetCharacterCardId);

        record.Events = events;
        var roundTripped = MatchRecordMapper.ToTranscriptDocument(record, registry);
        Assert.Equal(doc.CompactNotation, roundTripped.CompactNotation);
    }

    [Fact]
    public void Localization_SwitchesEnAndViWithoutChangingNotation()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var loc = new MatchRecorderLocalization(registry);

        Assert.Equal("New Match", loc.Text("New Match", "Tạo trận mới"));
        Assert.Equal("Lyney", loc.GetCardName(1310));

        var ev = new DamageCalculatedEvent(1, 1, 1, GamePhase.ActionPhase, PlayerId.P1, PlayerId.P2, 0, 1310, ElementType.Pyro, 3, 0, 2, 0, false, 5, 10, 5);
        var enText = loc.FormatEvent(ev);
        loc.SetLanguage("vi-vn");
        var viText = loc.FormatEvent(ev);

        Assert.Equal("Tạo trận mới", loc.Text("New Match", "Tạo trận mới"));
        Assert.Contains("took 5 Pyro DMG", enText);
        Assert.Contains("nhận 5 sát thương Pyro", viText);
    }
}
