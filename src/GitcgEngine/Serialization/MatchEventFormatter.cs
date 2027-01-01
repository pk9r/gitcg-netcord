using GitcgEngine.Cards;
using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Serialization;

public interface ICardNameResolver
{
    string ResolveCardName(int cardId, string lang);
}

public sealed class RegistryCardNameResolver(CardDefinitionRegistry registry) : ICardNameResolver
{
    public string ResolveCardName(int cardId, string lang) =>
        registry.GetRoleDefinition(cardId)?.Name
        ?? registry.GetActionDefinition(cardId)?.Name
        ?? $"#{cardId}";
}

/// <summary>
/// Produces bilingual (en-us / vi-vn) human-readable descriptions from typed match events
/// without modifying the canonical language-neutral Compact Notation.
/// </summary>
public static class MatchEventFormatter
{
    public static string Format(MatchEvent ev, ICardNameResolver? names = null, string lang = "en-us")
    {
        ArgumentNullException.ThrowIfNull(ev);
        var isVi = string.Equals(lang, "vi-vn", StringComparison.OrdinalIgnoreCase);

        string Card(int id) => names?.ResolveCardName(id, lang) ?? $"#{id}";
        string MaybeCard(MaybeKnown<int> id) => id.TryGetValue(out var known) ? Card(known) : (isVi ? "lá ẩn (?)" : "unknown card (?)");
        string Side(PlayerId? p) => p?.ToString() ?? (isVi ? "Hệ thống" : "System");

        return ev switch
        {
            MatchStartedEvent ms => isVi
                ? $"Bắt đầu trận đấu (phiên bản {ms.GameVersion}, chế độ {ms.RngMode}, đi trước: {ms.FirstPlayer})."
                : $"Match started (version {ms.GameVersion}, mode {ms.RngMode}, first: {ms.FirstPlayer}).",
            RoundStartedEvent r => isVi
                ? $"Bắt đầu hiệp {r.Round} ({r.FirstPlayer} đi trước)."
                : $"Round {r.Round} started ({r.FirstPlayer} goes first).",
            PhaseChangedEvent pc => isVi
                ? $"Chuyển pha: {pc.PreviousPhase} → {pc.Phase}."
                : $"Phase changed: {pc.PreviousPhase} → {pc.Phase}.",
            CardDrawnEvent cd => isVi
                ? $"{Side(cd.PlayerSide)} rút {MaybeCard(cd.CardId)} (slot #{cd.CardInstanceId}){(cd.OverdrawnBurned ? " — cháy bài do đầy tay" : string.Empty)}."
                : $"{Side(cd.PlayerSide)} drew {MaybeCard(cd.CardId)} (slot #{cd.CardInstanceId}){(cd.OverdrawnBurned ? " — burned (hand full)" : string.Empty)}.",
            CardDiscardedEvent disc => isVi
                ? $"{Side(disc.PlayerSide)} bỏ {MaybeCard(disc.CardId)} ({disc.Reason})."
                : $"{Side(disc.PlayerSide)} discarded {MaybeCard(disc.CardId)} ({disc.Reason}).",
            CardRevealedEvent cr => isVi
                ? $"{Side(cr.PlayerSide)} lộ lá bài slot #{cr.CardInstanceId}: {Card(cr.CardId)}."
                : $"{Side(cr.PlayerSide)} revealed slot #{cr.CardInstanceId}: {Card(cr.CardId)}.",
            DiceRolledEvent dr => isVi
                ? $"{Side(dr.PlayerSide)} tung {dr.Dice.Count} xúc xắc: [{string.Join(", ", dr.Dice.Select(d => d.Type))}]."
                : $"{Side(dr.PlayerSide)} rolled {dr.Dice.Count} dice: [{string.Join(", ", dr.Dice.Select(d => d.Type))}].",
            DiceRerolledEvent rr => isVi
                ? $"{Side(rr.PlayerSide)} đổi lại {rr.ReplacedDieIds.Count} xúc xắc."
                : $"{Side(rr.PlayerSide)} rerolled {rr.ReplacedDieIds.Count} dice.",
            DieRevealedEvent drv => isVi
                ? $"{Side(drv.PlayerSide)} lộ xúc xắc #{drv.DieId}: {drv.ActualType}."
                : $"{Side(drv.PlayerSide)} revealed die #{drv.DieId}: {drv.ActualType}.",
            DiceSpentEvent ds => isVi
                ? $"{Side(ds.PlayerSide)} tiêu {ds.SpentDice.Count} xúc xắc ({ds.Reason})."
                : $"{Side(ds.PlayerSide)} spent {ds.SpentDice.Count} dice ({ds.Reason}).",
            CharacterSelectedEvent cs => isVi
                ? $"{Side(cs.PlayerSide)} chọn {Card(cs.CharacterCardId)} ({cs.Reason})."
                : $"{Side(cs.PlayerSide)} selected {Card(cs.CharacterCardId)} ({cs.Reason}).",
            CharacterSwitchedEvent sw => isVi
                ? $"{Side(sw.PlayerSide)} đổi sang {Card(sw.ToCharacterCardId)}{(sw.IsFastAction ? " (hành động nhanh)" : string.Empty)}."
                : $"{Side(sw.PlayerSide)} switched to {Card(sw.ToCharacterCardId)}{(sw.IsFastAction ? " (fast action)" : string.Empty)}.",
            SkillDeclaredEvent sd => isVi
                ? $"{Side(sd.PlayerSide)} - {Card(sd.CharacterCardId)} dùng kỹ năng #{sd.SkillIndex} ({sd.SkillType})."
                : $"{Side(sd.PlayerSide)} - {Card(sd.CharacterCardId)} used skill #{sd.SkillIndex} ({sd.SkillType}).",
            CardPlayedEvent cp => isVi
                ? $"{Side(cp.PlayerSide)} đánh lá {Card(cp.CardId)}."
                : $"{Side(cp.PlayerSide)} played {Card(cp.CardId)}.",
            CardTunedEvent ct => isVi
                ? $"{Side(ct.PlayerSide)} điều hòa xúc xắc: {ct.FromType} → {ct.ToType}."
                : $"{Side(ct.PlayerSide)} tuned a die: {ct.FromType} → {ct.ToType}.",
            DamageCalculatedEvent dmg => isVi
                ? $"{Card(dmg.TargetCharacterCardId)} ({dmg.TargetPlayer}) nhận {dmg.FinalDamage} sát thương {dmg.Element}{(dmg.IsPiercing ? " xuyên thấu" : string.Empty)} (HP {dmg.HpBefore} → {dmg.HpAfter})."
                : $"{Card(dmg.TargetCharacterCardId)} ({dmg.TargetPlayer}) took {dmg.FinalDamage} {dmg.Element}{(dmg.IsPiercing ? " piercing" : string.Empty)} DMG (HP {dmg.HpBefore} → {dmg.HpAfter}).",
            ElementAppliedEvent ea => isVi
                ? $"{Card(ea.TargetCharacterCardId)} ({ea.TargetPlayer}) dính ấn {ea.Element}."
                : $"{Card(ea.TargetCharacterCardId)} ({ea.TargetPlayer}) affected by {ea.Element}.",
            ElementalReactionTriggeredEvent rx => isVi
                ? $"Phản ứng {rx.Reaction} trên {Card(rx.TargetCharacterCardId)} ({rx.TriggerElement} + {rx.AuraElement})."
                : $"Reaction {rx.Reaction} triggered on {Card(rx.TargetCharacterCardId)} ({rx.TriggerElement} + {rx.AuraElement}).",
            HealingAppliedEvent h => isVi
                ? $"{Card(h.TargetCharacterCardId)} hồi {h.Amount} HP (HP {h.HpBefore} → {h.HpAfter})."
                : $"{Card(h.TargetCharacterCardId)} healed {h.Amount} HP (HP {h.HpBefore} → {h.HpAfter}).",
            EnergyChangedEvent en => isVi
                ? $"{Card(en.CharacterCardId)} thay đổi Năng Lượng: {en.EnergyBefore} → {en.EnergyAfter} ({en.Reason})."
                : $"{Card(en.CharacterCardId)} energy changed: {en.EnergyBefore} → {en.EnergyAfter} ({en.Reason}).",
            StatusChangedEvent st => isVi
                ? $"Trạng thái {st.Status.StatusKey}: {st.Action}."
                : $"Status {st.Status.StatusKey}: {st.Action}.",
            SummonChangedEvent su => isVi
                ? $"Vật triệu hồi {su.Summon.SummonKey}: {su.Action}."
                : $"Summon {su.Summon.SummonKey}: {su.Action}.",
            SupportChangedEvent sp => isVi
                ? $"Hỗ trợ {sp.Support.SupportKey}: {sp.Action}."
                : $"Support {sp.Support.SupportKey}: {sp.Action}.",
            ChoiceRequestedEvent crq => isVi
                ? $"Chờ {Side(crq.PlayerSide)} lựa chọn ({crq.Choice.ChoiceId})."
                : $"Awaiting choice from {Side(crq.PlayerSide)} ({crq.Choice.ChoiceId}).",
            ChoiceSubmittedEvent csub => isVi
                ? $"{Side(csub.PlayerSide)} đã chọn [{string.Join(", ", csub.SelectedOptionIds)}] cho {csub.ChoiceId}."
                : $"{Side(csub.PlayerSide)} chose [{string.Join(", ", csub.SelectedOptionIds)}] for {csub.ChoiceId}.",
            CharacterDefeatedEvent def => isVi
                ? $"{Card(def.CharacterCardId)} ({Side(def.PlayerSide)}) bị hạ gục!"
                : $"{Card(def.CharacterCardId)} ({Side(def.PlayerSide)}) was defeated!",
            RoundEndDeclaredEvent end => isVi
                ? $"{Side(end.PlayerSide)} tuyên bố kết thúc hiệp{(end.BecameFirstNextRound ? " (giành quyền đi trước hiệp sau)" : string.Empty)}."
                : $"{Side(end.PlayerSide)} declared end of round{(end.BecameFirstNextRound ? " (goes first next round)" : string.Empty)}.",
            EffectTriggeredEvent eff => isVi
                ? $"Hiệu ứng {eff.EffectKey} từ {Card(eff.SourceCardId)}."
                : $"Effect {eff.EffectKey} triggered from {Card(eff.SourceCardId)}.",
            MatchEndedEvent me => me.Winner.HasValue
                ? (isVi ? $"Trận đấu kết thúc — {me.Winner.Value} chiến thắng ({me.Reason})!" : $"Match ended — {me.Winner.Value} wins ({me.Reason})!")
                : (isVi ? $"Trận đấu kết thúc — Hòa ({me.Reason})." : $"Match ended — Draw ({me.Reason})."),
            _ => ev.GetType().Name
        };
    }
}
