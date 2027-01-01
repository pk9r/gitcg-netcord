using System.Text.Json;
using GitcgEngine.Cards;
using GitcgEngine.Commands;
using GitcgEngine.Engine;
using GitcgEngine.Events;
using GitcgEngine.Model;
using GitcgEngine.Serialization;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder.Persistence;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder;

public static class MatchRecordMapper
{
    public static (MatchRecord Record, List<MatchRecordEvent> Events) ToEntities(
        MatchTranscriptDocument document,
        string? title = null,
        Guid? existingId = null
    )
    {
        ArgumentNullException.ThrowIfNull(document);

        var p1Deck = new List<int>();
        var p2Deck = new List<int>();
        var startCmd = document.Commands.OfType<StartMatchCommand>().FirstOrDefault();
        if (startCmd is not null)
        {
            p1Deck = [.. startCmd.P1Deck.ActionCardIds];
            p2Deck = [.. startCmd.P2Deck.ActionCardIds];
        }

        var record = new MatchRecord
        {
            Id = existingId ?? Guid.Empty,
            Title = string.IsNullOrWhiteSpace(title) ? document.Metadata.Title : title.Trim(),
            GameVersion = document.GameVersion,
            RngMode = document.RngMode.ToString(),
            Seed = document.Seed.HasValue ? unchecked((long)document.Seed.Value) : null,
            Status = document.Metadata.Winner.HasValue || !string.IsNullOrWhiteSpace(document.Metadata.EndReason)
                ? "Completed"
                : "InProgress",
            Player1Name = document.Metadata.Player1Name,
            Player2Name = document.Metadata.Player2Name,
            Player1RoleCardIds = document.Metadata.Player1RoleCardIds?.ToList() ?? [],
            Player2RoleCardIds = document.Metadata.Player2RoleCardIds?.ToList() ?? [],
            Player1DeckCardIds = p1Deck,
            Player2DeckCardIds = p2Deck,
            Player1SharingCode = document.Metadata.Player1SharingCode,
            Player2SharingCode = document.Metadata.Player2SharingCode,
            WinnerSide = document.Metadata.Winner?.ToString(),
            EndReason = document.Metadata.EndReason,
            TotalRounds = document.Metadata.TotalRounds,
            IsPartialInfo = document.Metadata.IsPartialInfo,
            CommandsJson = JsonSerializer.Serialize<IReadOnlyList<MatchCommand>>(document.Commands, EngineJsonDefaults.Options)
        };

        var events = document.Events
            .Select(ev => ToEventEntity(ev))
            .ToList();

        return (record, events);
    }

    public static MatchRecordEvent ToEventEntity(MatchEvent ev)
    {
        int? primaryCardId = ev switch
        {
            CardPlayedEvent cp => cp.CardId,
            CardTunedEvent ct => ct.CardId > 0 ? ct.CardId : null,
            CardRevealedEvent cr => cr.CardId,
            CardDrawnEvent cd when cd.CardId.TryGetValue(out var id) => id,
            CardDiscardedEvent disc when disc.CardId.TryGetValue(out var id) => id,
            SkillDeclaredEvent sd => sd.CharacterCardId,
            CharacterSelectedEvent cs => cs.CharacterCardId,
            CharacterSwitchedEvent sw => sw.ToCharacterCardId,
            CharacterDefeatedEvent def => def.CharacterCardId,
            EffectTriggeredEvent eff => eff.SourceCardId > 0 ? eff.SourceCardId : null,
            _ => null
        };

        var reactionType = ev is ElementalReactionTriggeredEvent rx
            ? rx.Reaction.ToString()
            : null;

        int? targetCharCardId = ev switch
        {
            DamageCalculatedEvent dmg => dmg.TargetCharacterCardId,
            ElementAppliedEvent ea => ea.TargetCharacterCardId,
            ElementalReactionTriggeredEvent rxEvent => rxEvent.TargetCharacterCardId,
            HealingAppliedEvent h => h.TargetCharacterCardId,
            _ => null
        };

        int? damageAmount = ev is DamageCalculatedEvent d ? d.FinalDamage : null;

        return new MatchRecordEvent
        {
            Sequence = ev.Sequence,
            SourceCommandSeq = ev.SourceCommandSeq,
            Round = ev.Round,
            Phase = ev.Phase.ToString(),
            PlayerSide = ev.PlayerSide?.ToString(),
            EventType = ResolveEventTypeName(ev),
            PrimaryCardId = primaryCardId,
            ReactionType = reactionType,
            TargetCharacterCardId = targetCharCardId,
            DamageAmount = damageAmount,
            PayloadJson = JsonSerializer.Serialize<MatchEvent>(ev, EngineJsonDefaults.Options)
        };
    }

    public static MatchTranscriptDocument ToTranscriptDocument(
        MatchRecord record,
        CardDefinitionRegistry registry
    )
    {
        ArgumentNullException.ThrowIfNull(record);

        var commands = JsonSerializer.Deserialize<List<MatchCommand>>(record.CommandsJson, EngineJsonDefaults.Options) ?? [];
        if (commands.Count > 0)
        {
            try
            {
                var rebuilt = MatchEngine.RebuildFromCommands(commands, registry);
                return MatchTranscriptSerializer.FromEngine(rebuilt, new MatchTranscriptMetadata(
                    Title: record.Title,
                    Player1Name: record.Player1Name,
                    Player2Name: record.Player2Name,
                    Player1RoleCardIds: record.Player1RoleCardIds,
                    Player2RoleCardIds: record.Player2RoleCardIds,
                    Player1SharingCode: record.Player1SharingCode,
                    Player2SharingCode: record.Player2SharingCode,
                    RecordedAtUtc: record.CreatedAt
                ));
            }
            catch (InvalidOperationException)
            {
                // Fall back to stored events if commands were recorded against a future/older patch.
            }
        }

        var events = record.Events
            .OrderBy(e => e.Sequence)
            .Select(e => JsonSerializer.Deserialize<MatchEvent>(e.PayloadJson, EngineJsonDefaults.Options))
            .Where(e => e is not null)
            .Cast<MatchEvent>()
            .ToArray();

        _ = Enum.TryParse<RngMode>(record.RngMode, ignoreCase: true, out var mode);
        PlayerId? winner = Enum.TryParse<PlayerId>(record.WinnerSide, ignoreCase: true, out var parsedWinner)
            ? parsedWinner
            : null;

        var doc = new MatchTranscriptDocument(
            SchemaVersion: MatchTranscriptSerializer.CurrentSchemaVersion,
            GameVersion: record.GameVersion,
            RngMode: mode,
            Seed: record.Seed.HasValue ? unchecked((ulong)record.Seed.Value) : null,
            Metadata: new MatchTranscriptMetadata(
                Title: record.Title,
                Player1Name: record.Player1Name,
                Player2Name: record.Player2Name,
                Player1RoleCardIds: record.Player1RoleCardIds,
                Player2RoleCardIds: record.Player2RoleCardIds,
                Player1SharingCode: record.Player1SharingCode,
                Player2SharingCode: record.Player2SharingCode,
                Winner: winner,
                EndReason: record.EndReason,
                TotalRounds: record.TotalRounds,
                IsPartialInfo: record.IsPartialInfo,
                RecordedAtUtc: record.CreatedAt
            ),
            Commands: commands,
            Events: events,
            CompactNotation: string.Empty
        );

        return doc with { CompactNotation = CompactNotationFormatter.Format(doc) };
    }

    private static string ResolveEventTypeName(MatchEvent ev) => ev switch
    {
        MatchStartedEvent => "match_started",
        RoundStartedEvent => "round_started",
        PhaseChangedEvent => "phase_changed",
        CardDrawnEvent => "card_drawn",
        CardDiscardedEvent => "card_discarded",
        CardRevealedEvent => "card_revealed",
        DiceRolledEvent => "dice_rolled",
        DiceRerolledEvent => "dice_rerolled",
        DieRevealedEvent => "die_revealed",
        CharacterSelectedEvent => "character_selected",
        MatchEndedEvent => "match_ended",
        CharacterSwitchedEvent => "character_switched",
        SkillDeclaredEvent => "skill_declared",
        CardPlayedEvent => "card_played",
        CardTunedEvent => "card_tuned",
        DiceSpentEvent => "dice_spent",
        EffectTriggeredEvent => "effect_triggered",
        DamageCalculatedEvent => "damage_calculated",
        ElementAppliedEvent => "element_applied",
        ElementalReactionTriggeredEvent => "elemental_reaction_triggered",
        HealingAppliedEvent => "healing_applied",
        EnergyChangedEvent => "energy_changed",
        StatusChangedEvent => "status_changed",
        SummonChangedEvent => "summon_changed",
        SupportChangedEvent => "support_changed",
        ChoiceRequestedEvent => "choice_requested",
        ChoiceSubmittedEvent => "choice_submitted",
        CharacterDefeatedEvent => "character_defeated",
        RoundEndDeclaredEvent => "round_end_declared",
        _ => ev.GetType().Name
    };
}
