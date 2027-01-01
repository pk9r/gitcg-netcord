using System.Text;
using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Serialization;

public sealed record ParsedCompactNotation(
    string GameVersion,
    RngMode RngMode,
    PlayerId FirstPlayer,
    ulong? Seed,
    IReadOnlyList<int> P1RoleCardIds,
    IReadOnlyList<int> P2RoleCardIds,
    IReadOnlyList<string> EventLines
);

/// <summary>
/// Deterministic, language-neutral canonical English compact notation formatter and baseline parser.
/// Output never varies with UI locale.
/// </summary>
public static class CompactNotationFormatter
{
    public static string Format(MatchTranscriptDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var started = document.Events.OfType<MatchStartedEvent>().FirstOrDefault();
        var firstPlayer = started?.FirstPlayer ?? PlayerId.P1;
        var p1Roles = document.Metadata.Player1RoleCardIds ?? started?.P1RoleCardIds ?? [];
        var p2Roles = document.Metadata.Player2RoleCardIds ?? started?.P2RoleCardIds ?? [];

        var sb = new StringBuilder();
        sb.Append($"@ver {document.GameVersion} | @mode {document.RngMode.ToString().ToLowerInvariant()} | @first {firstPlayer}");
        if (document.Seed.HasValue)
        {
            sb.Append($" | @seed {document.Seed.Value}");
        }
        sb.AppendLine();

        sb.Append($"@p1 [{string.Join(',', p1Roles)}]");
        if (!string.IsNullOrWhiteSpace(document.Metadata.Player1SharingCode))
        {
            sb.Append($" | code:{document.Metadata.Player1SharingCode}");
        }
        sb.AppendLine();

        sb.Append($"@p2 [{string.Join(',', p2Roles)}]");
        if (!string.IsNullOrWhiteSpace(document.Metadata.Player2SharingCode))
        {
            sb.Append($" | code:{document.Metadata.Player2SharingCode}");
        }
        sb.AppendLine();

        foreach (var ev in document.Events)
        {
            var line = FormatEvent(ev);
            if (!string.IsNullOrEmpty(line))
            {
                sb.AppendLine(line);
            }
        }

        return sb.ToString().TrimEnd('\r', '\n');
    }

    public static string FormatEvent(MatchEvent ev)
    {
        var prefix = ev.PlayerSide.HasValue ? $"R{ev.Round}.{ev.PlayerSide.Value}" : $"R{ev.Round}";

        return ev switch
        {
            MatchStartedEvent or PhaseChangedEvent => string.Empty,
            RoundStartedEvent r => $"R{r.Round}.START first:{r.FirstPlayer}",
            CharacterSelectedEvent cs => $"{prefix} PICK#{cs.CharacterSlotIndex}({cs.CharacterCardId}) [{cs.Reason}]",
            DiceRolledEvent dr => $"{prefix} ROLL [{FormatDice(dr.Dice)}]",
            DiceRerolledEvent rr => $"{prefix} REROLL [{string.Join(',', rr.ReplacedDieIds)}]->[{FormatDice(rr.NewDice)}]",
            DiceSpentEvent ds => $"{prefix} SPEND [{FormatDice(ds.SpentDice)}] ({ds.Reason})",
            CardDrawnEvent cd => $"{prefix} DRAW#{cd.CardInstanceId}({(cd.CardId.IsKnown ? cd.CardId.Value : "?")})" + (cd.OverdrawnBurned ? " BURN" : string.Empty),
            CardDiscardedEvent disc => $"{prefix} DISCARD#{disc.CardInstanceId}({(disc.CardId.IsKnown ? disc.CardId.Value : "?")}) [{disc.Reason}]",
            CardRevealedEvent cr => $"{prefix} REVEAL#{cr.CardInstanceId}={cr.CardId}",
            DieRevealedEvent dr => $"{prefix} REVEAL_DIE#{dr.DieId}={DieCode(dr.ActualType)}",
            CardPlayedEvent cp => $"{prefix} PLAY#{cp.CardId}",
            CardTunedEvent ct => $"{prefix} TUNE#{ct.CardId}({DieCode(ct.FromType)}->{DieCode(ct.ToType)})",
            SkillDeclaredEvent sd => $"{prefix} S{sd.SkillIndex}({sd.CharacterCardId})",
            CharacterSwitchedEvent sw => $"{prefix} SW {sw.FromSlotIndex}->{sw.ToSlotIndex}({sw.ToCharacterCardId})" + (sw.IsFastAction ? " FAST" : string.Empty),
            DamageCalculatedEvent dmg => $"{prefix} DMG {dmg.TargetPlayer}.C{dmg.TargetCharacterSlotIndex} -{dmg.FinalDamage}HP ({ElementCode(dmg.Element)}{(dmg.IsPiercing ? ",PIERCE" : string.Empty)}) [{dmg.HpBefore}->{dmg.HpAfter}]",
            ElementAppliedEvent ea => $"{prefix} AURA {ea.TargetPlayer}.C{ea.TargetCharacterSlotIndex} +{ElementCode(ea.Element)}",
            ElementalReactionTriggeredEvent rx => $"{prefix} RX {rx.TargetPlayer}.C{rx.TargetCharacterSlotIndex} {rx.Reaction}({ElementCode(rx.TriggerElement)}+{ElementCode(rx.AuraElement)})",
            HealingAppliedEvent h => $"{prefix} HEAL {h.TargetPlayer}.C{h.TargetCharacterSlotIndex} +{h.Amount}HP [{h.HpBefore}->{h.HpAfter}]",
            EnergyChangedEvent en => $"{prefix} ENERGY C{en.CharacterSlotIndex} {en.EnergyBefore}->{en.EnergyAfter}",
            StatusChangedEvent st => $"{prefix} STATUS {st.Action.ToUpperInvariant()} {st.Status.StatusKey}" + (st.Status.Counter is not null ? $"({st.Status.Counter.Value})" : string.Empty),
            SummonChangedEvent su => $"{prefix} SUMMON {su.Action.ToUpperInvariant()} {su.Summon.SummonKey}" + (su.Summon.Counter is not null ? $"({su.Summon.Counter.Value})" : string.Empty),
            SupportChangedEvent sp => $"{prefix} SUPPORT {sp.Action.ToUpperInvariant()} {sp.Support.SupportKey}" + (sp.Support.Counter is not null ? $"({sp.Support.Counter.Value})" : string.Empty),
            ChoiceRequestedEvent crq => $"{prefix} CHOICE_REQ {crq.Choice.ChoiceId} [{string.Join(',', crq.Choice.OptionIds)}]",
            ChoiceSubmittedEvent csub => $"{prefix} CHOICE {csub.ChoiceId}=[{string.Join(',', csub.SelectedOptionIds)}]",
            CharacterDefeatedEvent def => $"{prefix} KO C{def.CharacterSlotIndex}({def.CharacterCardId})",
            RoundEndDeclaredEvent end => $"{prefix} END" + (end.BecameFirstNextRound ? $" first_next:{end.PlayerSide}" : string.Empty),
            EffectTriggeredEvent eff => $"{prefix} EFF#{eff.SourceCardId} {eff.EffectKey}",
            MatchEndedEvent me => me.Winner.HasValue ? $"RESULT WIN:{me.Winner.Value} [{me.Reason}]" : $"RESULT DRAW [{me.Reason}]",
            _ => $"{prefix} {ev.GetType().Name}"
        };
    }

    public static bool TryParse(
        string notation,
        out ParsedCompactNotation? parsed,
        out IReadOnlyList<string> errors
    )
    {
        var errs = new List<string>();
        parsed = null;

        if (string.IsNullOrWhiteSpace(notation))
        {
            errs.Add("Notation payload is empty.");
            errors = errs;
            return false;
        }

        string? version = null;
        RngMode? mode = null;
        PlayerId? first = null;
        ulong? seed = null;
        var p1Roles = new List<int>();
        var p2Roles = new List<int>();
        var bodyLines = new List<string>();

        var lines = notation.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("@ver ", StringComparison.Ordinal))
            {
                var segments = line.Split('|', StringSplitOptions.TrimEntries);
                foreach (var seg in segments)
                {
                    var parts = seg.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length != 2)
                    {
                        errs.Add($"Line {i + 1}: invalid header segment '{seg}'.");
                        continue;
                    }

                    switch (parts[0])
                    {
                        case "@ver":
                            version = parts[1];
                            break;
                        case "@mode":
                            if (Enum.TryParse<RngMode>(parts[1], ignoreCase: true, out var parsedMode))
                                mode = parsedMode;
                            else
                                errs.Add($"Line {i + 1}: unknown mode '{parts[1]}'.");
                            break;
                        case "@first":
                            if (Enum.TryParse<PlayerId>(parts[1], ignoreCase: true, out var parsedFirst))
                                first = parsedFirst;
                            else
                                errs.Add($"Line {i + 1}: unknown first player '{parts[1]}'.");
                            break;
                        case "@seed":
                            if (ulong.TryParse(parts[1], out var parsedSeed))
                                seed = parsedSeed;
                            else
                                errs.Add($"Line {i + 1}: invalid seed '{parts[1]}'.");
                            break;
                        default:
                            errs.Add($"Line {i + 1}: unknown header key '{parts[0]}'.");
                            break;
                    }
                }
            }
            else if (line.StartsWith("@p1 ", StringComparison.Ordinal))
            {
                ParseRoleHeader(line, p1Roles, i + 1, errs);
            }
            else if (line.StartsWith("@p2 ", StringComparison.Ordinal))
            {
                ParseRoleHeader(line, p2Roles, i + 1, errs);
            }
            else
            {
                bodyLines.Add(line);
            }
        }

        if (string.IsNullOrWhiteSpace(version)) errs.Add("Missing @ver header.");
        if (!mode.HasValue) errs.Add("Missing @mode header.");
        if (!first.HasValue) errs.Add("Missing @first header.");

        errors = errs;
        if (errs.Count > 0)
        {
            return false;
        }

        parsed = new ParsedCompactNotation(version!, mode!.Value, first!.Value, seed, p1Roles, p2Roles, bodyLines);
        return true;
    }

    private static void ParseRoleHeader(string line, List<int> target, int lineNumber, List<string> errors)
    {
        var open = line.IndexOf('[');
        var close = line.IndexOf(']');
        if (open < 0 || close <= open)
        {
            errors.Add($"Line {lineNumber}: missing [roleIds] list.");
            return;
        }

        var inner = line[(open + 1)..close];
        if (string.IsNullOrWhiteSpace(inner))
        {
            return;
        }

        foreach (var token in inner.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(token, out var id))
            {
                target.Add(id);
            }
            else
            {
                errors.Add($"Line {lineNumber}: invalid role ID '{token}'.");
            }
        }
    }

    public static string DieCode(DiceType die) => die switch
    {
        DiceType.Omni => "O",
        DiceType.Cryo => "C",
        DiceType.Hydro => "H",
        DiceType.Pyro => "P",
        DiceType.Electro => "E",
        DiceType.Anemo => "A",
        DiceType.Geo => "G",
        DiceType.Dendro => "D",
        _ => "?"
    };

    public static string ElementCode(ElementType element) => element switch
    {
        ElementType.Cryo => "C",
        ElementType.Hydro => "H",
        ElementType.Pyro => "P",
        ElementType.Electro => "E",
        ElementType.Anemo => "A",
        ElementType.Geo => "G",
        ElementType.Dendro => "D",
        ElementType.Physical => "PHY",
        _ => "NONE"
    };

    private static string FormatDice(IReadOnlyList<DieInstance> dice) =>
        string.Join(',', dice.Select(d => DieCode(d.Type)));
}
