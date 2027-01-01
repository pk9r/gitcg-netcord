using GitcgEngine.Adapters;
using GitcgEngine.Cards.Packs;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using GitcgEngine.Serialization;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class CompactNotationTests
{
    private sealed class DummyExternalAdapter : IExternalReplayAdapter
    {
        public string FormatName => "dummy-external";
        public bool CanImport(ReadOnlySpan<char> payload) => payload.StartsWith("DUMMY:");
        public MatchTranscriptDocument Import(string payload) =>
            MatchTranscriptSerializer.Deserialize(payload["DUMMY:".Length..]);
        public string Export(MatchTranscriptDocument document) =>
            "DUMMY:" + MatchTranscriptSerializer.Serialize(document);
    }

    [Fact]
    public void MatchTranscriptSerializer_RoundTripsAndRejectsUnsupportedSchemaVersion()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = new MatchEngine(registry);
        var d1 = new DeckSetup([1614, 1315, 1612], Enumerable.Repeat(332004, 30).ToArray());
        var d2 = new DeckSetup([1310, 1408, 2306], Enumerable.Repeat(332001, 30).ToArray());

        Assert.True(engine.Apply(new StartMatchCommand("current", RngMode.Simulated, d1, d2, Seed: 123UL, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        Assert.True(engine.Apply(new ConcedeCommand(PlayerId.P2)).Succeeded);

        var doc = MatchTranscriptSerializer.FromEngine(engine, new MatchTranscriptMetadata(Title: "Test Match", Player1Name: "Alice", Player2Name: "Bob"));
        Assert.Equal(1, doc.SchemaVersion);
        Assert.Equal(PlayerId.P1, doc.Metadata.Winner);
        Assert.False(doc.Metadata.IsPartialInfo);

        var json = MatchTranscriptSerializer.Serialize(doc, indented: true);
        var loaded = MatchTranscriptSerializer.Deserialize(json);

        Assert.Equal(doc.CompactNotation, loaded.CompactNotation);
        Assert.Equal(doc.Commands.Count, loaded.Commands.Count);
        Assert.Equal(doc.Events.Count, loaded.Events.Count);
        Assert.Equal("Alice", loaded.Metadata.Player1Name);

        var badVersionJson = json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 99", StringComparison.Ordinal);
        Assert.Throws<NotSupportedException>(() => MatchTranscriptSerializer.Deserialize(badVersionJson));
    }

    [Fact]
    public void CompactNotation_TryParse_ParsesHeaderAndIsLanguageNeutral()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var engine = new MatchEngine(registry);
        var d1 = new DeckSetup([1104, 1402, 2602], Enumerable.Repeat(332004, 30).ToArray());
        var d2 = new DeckSetup([1310, 1408, 2306], Enumerable.Repeat(332001, 30).ToArray());

        Assert.True(engine.Apply(new StartMatchCommand("current", RngMode.External, d1, d2, InitialFirstPlayer: PlayerId.P1)).Succeeded);
        var doc = MatchTranscriptSerializer.FromEngine(engine);

        Assert.True(doc.Metadata.IsPartialInfo);
        Assert.True(CompactNotationFormatter.TryParse(doc.CompactNotation, out var parsed, out var errors));
        Assert.Empty(errors);
        Assert.NotNull(parsed);
        Assert.Equal("current", parsed.GameVersion);
        Assert.Equal(RngMode.External, parsed.RngMode);
        Assert.Equal(PlayerId.P1, parsed.FirstPlayer);
        Assert.Equal([1104, 1402, 2602], parsed.P1RoleCardIds);
        Assert.Equal([1310, 1408, 2306], parsed.P2RoleCardIds);
        Assert.Contains(parsed.EventLines, l => l.Contains("DRAW#") && l.Contains("(?)"));
    }

    [Fact]
    public void CompactNotation_TryParse_RejectsInvalidHeader()
    {
        Assert.False(CompactNotationFormatter.TryParse("invalid line only", out _, out var errors));
        Assert.Contains(errors, e => e.Contains("@ver"));
        Assert.Contains(errors, e => e.Contains("@mode"));
        Assert.Contains(errors, e => e.Contains("@first"));
    }

    [Fact]
    public void MatchEventFormatter_ProducesDistinctEnglishAndVietnameseOutputs()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var names = new RegistryCardNameResolver(registry);

        var unknownDraw = new CardDrawnEvent(1, 1, 0, GamePhase.Mulligan, PlayerId.P2, 31, MaybeKnown<int>.Unknown);
        Assert.Contains("unknown card (?)", MatchEventFormatter.Format(unknownDraw, names, "en-us"));
        Assert.Contains("lá ẩn (?)", MatchEventFormatter.Format(unknownDraw, names, "vi-vn"));

        var dmg = new DamageCalculatedEvent(2, 2, 1, GamePhase.ActionPhase, PlayerId.P1, PlayerId.P2, 0, 1310, ElementType.Pyro, 3, 0, 2, 0, false, 5, 10, 5);
        Assert.Contains("Lyney", MatchEventFormatter.Format(dmg, names, "en-us"));
        Assert.Contains("took 5 Pyro DMG", MatchEventFormatter.Format(dmg, names, "en-us"));
        Assert.Contains("Lyney", MatchEventFormatter.Format(dmg, names, "vi-vn"));
        Assert.Contains("nhận 5 sát thương Pyro", MatchEventFormatter.Format(dmg, names, "vi-vn"));
    }

    [Fact]
    public void ExternalReplayAdapterRegistry_FindsAndRunsAdapter()
    {
        var registry = new ExternalReplayAdapterRegistry().Register(new DummyExternalAdapter());
        Assert.Null(registry.FindImportAdapter("UNKNOWN:payload"));

        var adapter = registry.FindImportAdapter("DUMMY:{}");
        Assert.NotNull(adapter);
        Assert.Equal("dummy-external", adapter.FormatName);

        var engine = new MatchEngine(MvpCurrentPack.CreateRegistry());
        var deck = new DeckSetup([1104, 1402, 2602], Enumerable.Repeat(332004, 30).ToArray());
        engine.Apply(new StartMatchCommand("current", RngMode.Simulated, deck, deck, Seed: 5UL));
        engine.Apply(new ConcedeCommand(PlayerId.P1));
        var doc = MatchTranscriptSerializer.FromEngine(engine);

        var exported = adapter.Export(doc);
        Assert.StartsWith("DUMMY:", exported);
        var imported = adapter.Import(exported);
        Assert.Equal(doc.CompactNotation, imported.CompactNotation);
    }
}
