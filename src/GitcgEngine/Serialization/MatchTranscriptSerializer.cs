using System.Text.Json;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Serialization;

public sealed record MatchTranscriptMetadata(
    string Title = "",
    string Player1Name = "Player 1",
    string Player2Name = "Player 2",
    IReadOnlyList<int>? Player1RoleCardIds = null,
    IReadOnlyList<int>? Player2RoleCardIds = null,
    string? Player1SharingCode = null,
    string? Player2SharingCode = null,
    PlayerId? Winner = null,
    string? EndReason = null,
    int TotalRounds = 0,
    bool IsPartialInfo = false,
    DateTimeOffset? RecordedAtUtc = null,
    string? Notes = null
);

public sealed record MatchTranscriptDocument(
    int SchemaVersion,
    string GameVersion,
    RngMode RngMode,
    ulong? Seed,
    MatchTranscriptMetadata Metadata,
    IReadOnlyList<MatchCommand> Commands,
    IReadOnlyList<MatchEvent> Events,
    string CompactNotation
);

public static class MatchTranscriptSerializer
{
    public const int CurrentSchemaVersion = 1;

    public static MatchTranscriptDocument FromEngine(
        MatchEngine engine,
        MatchTranscriptMetadata? metadata = null
    )
    {
        ArgumentNullException.ThrowIfNull(engine);

        var state = engine.State;
        var isPartial =
            state.P1.Hand.Any(c => !c.CardId.IsKnown) ||
            state.P2.Hand.Any(c => !c.CardId.IsKnown) ||
            state.P1.Deck.Any(c => !c.CardId.IsKnown) ||
            state.P2.Deck.Any(c => !c.CardId.IsKnown) ||
            state.P1.Dice.Any(d => d.Type == DiceType.Unknown) ||
            state.P2.Dice.Any(d => d.Type == DiceType.Unknown) ||
            engine.Events.Any(e => e is CardDrawnEvent cd && !cd.CardId.IsKnown);

        var resolvedMeta = (metadata ?? new MatchTranscriptMetadata()) with
        {
            Player1RoleCardIds = metadata?.Player1RoleCardIds ?? state.P1.Characters.Select(c => c.CardId).ToArray(),
            Player2RoleCardIds = metadata?.Player2RoleCardIds ?? state.P2.Characters.Select(c => c.CardId).ToArray(),
            Winner = state.Winner,
            EndReason = state.EndReason,
            TotalRounds = state.Round,
            IsPartialInfo = isPartial
        };

        var doc = new MatchTranscriptDocument(
            SchemaVersion: CurrentSchemaVersion,
            GameVersion: state.GameVersion,
            RngMode: state.RngMode,
            Seed: state.Seed,
            Metadata: resolvedMeta,
            Commands: engine.Commands.ToArray(),
            Events: engine.Events.ToArray(),
            CompactNotation: string.Empty
        );

        return doc with { CompactNotation = CompactNotationFormatter.Format(doc) };
    }

    public static string Serialize(MatchTranscriptDocument document, bool indented = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        var options = indented ? EngineJsonDefaults.CreateOptions(indented: true) : EngineJsonDefaults.Options;
        return JsonSerializer.Serialize(document, options);
    }

    public static MatchTranscriptDocument Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var doc = JsonSerializer.Deserialize<MatchTranscriptDocument>(json, EngineJsonDefaults.Options)
            ?? throw new InvalidOperationException("Failed to deserialize match transcript document.");

        if (doc.SchemaVersion != CurrentSchemaVersion)
        {
            throw new NotSupportedException(
                $"Unsupported transcript schemaVersion '{doc.SchemaVersion}'. Expected '{CurrentSchemaVersion}'."
            );
        }

        return doc;
    }
}
