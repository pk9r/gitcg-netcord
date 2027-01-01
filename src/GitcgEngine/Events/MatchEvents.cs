using System.Text.Json.Serialization;
using GitcgEngine.Model;

namespace GitcgEngine.Events;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
// Foundational Phase 1 events
[JsonDerivedType(typeof(MatchStartedEvent), "match_started")]
[JsonDerivedType(typeof(RoundStartedEvent), "round_started")]
[JsonDerivedType(typeof(PhaseChangedEvent), "phase_changed")]
[JsonDerivedType(typeof(CardDrawnEvent), "card_drawn")]
[JsonDerivedType(typeof(CardDiscardedEvent), "card_discarded")]
[JsonDerivedType(typeof(CardRevealedEvent), "card_revealed")]
[JsonDerivedType(typeof(DiceRolledEvent), "dice_rolled")]
[JsonDerivedType(typeof(DiceRerolledEvent), "dice_rerolled")]
[JsonDerivedType(typeof(DieRevealedEvent), "die_revealed")]
[JsonDerivedType(typeof(CharacterSelectedEvent), "character_selected")]
[JsonDerivedType(typeof(MatchEndedEvent), "match_ended")]
// Reserved Phase 2 combat & action event contracts
[JsonDerivedType(typeof(CharacterSwitchedEvent), "character_switched")]
[JsonDerivedType(typeof(SkillDeclaredEvent), "skill_declared")]
[JsonDerivedType(typeof(CardPlayedEvent), "card_played")]
[JsonDerivedType(typeof(CardTunedEvent), "card_tuned")]
[JsonDerivedType(typeof(DiceSpentEvent), "dice_spent")]
[JsonDerivedType(typeof(EffectTriggeredEvent), "effect_triggered")]
[JsonDerivedType(typeof(DamageCalculatedEvent), "damage_calculated")]
[JsonDerivedType(typeof(ElementAppliedEvent), "element_applied")]
[JsonDerivedType(typeof(ElementalReactionTriggeredEvent), "elemental_reaction_triggered")]
[JsonDerivedType(typeof(HealingAppliedEvent), "healing_applied")]
[JsonDerivedType(typeof(EnergyChangedEvent), "energy_changed")]
[JsonDerivedType(typeof(StatusChangedEvent), "status_changed")]
[JsonDerivedType(typeof(SummonChangedEvent), "summon_changed")]
[JsonDerivedType(typeof(SupportChangedEvent), "support_changed")]
[JsonDerivedType(typeof(ChoiceRequestedEvent), "choice_requested")]
[JsonDerivedType(typeof(ChoiceSubmittedEvent), "choice_submitted")]
[JsonDerivedType(typeof(CharacterDefeatedEvent), "character_defeated")]
[JsonDerivedType(typeof(RoundEndDeclaredEvent), "round_end_declared")]
public abstract record MatchEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    DateTimeOffset? TimestampUtc = null
);

public sealed record MatchStartedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    string GameVersion,
    RngMode RngMode,
    ulong? Seed,
    PlayerId FirstPlayer,
    IReadOnlyList<int> P1RoleCardIds,
    IReadOnlyList<int> P2RoleCardIds,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record RoundStartedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    PlayerId FirstPlayer,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record PhaseChangedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    GamePhase PreviousPhase,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record CardDrawnEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int CardInstanceId,
    MaybeKnown<int> CardId,
    bool OverdrawnBurned = false,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record CardDiscardedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int CardInstanceId,
    MaybeKnown<int> CardId,
    string Reason,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record CardRevealedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int CardInstanceId,
    int CardId,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record DiceRolledEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    IReadOnlyList<DieInstance> Dice,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record DiceRerolledEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    IReadOnlyList<int> ReplacedDieIds,
    IReadOnlyList<DieInstance> NewDice,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record DieRevealedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int DieId,
    DiceType ActualType,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record CharacterSelectedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int CharacterSlotIndex,
    int CharacterCardId,
    string Reason,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record MatchEndedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    PlayerId? Winner,
    string Reason,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

// Reserved Phase 2 event contracts
public sealed record CharacterSwitchedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int FromSlotIndex,
    int ToSlotIndex,
    int ToCharacterCardId,
    bool IsFastAction,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record SkillDeclaredEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int CharacterSlotIndex,
    int CharacterCardId,
    int SkillIndex,
    SkillType SkillType,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record CardPlayedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int CardInstanceId,
    int CardId,
    IReadOnlyList<int>? TargetRefs = null,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record CardTunedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int CardInstanceId,
    int CardId,
    int DieId,
    DiceType FromType,
    DiceType ToType,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record DiceSpentEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    IReadOnlyList<DieInstance> SpentDice,
    string Reason,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record EffectTriggeredEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int SourceCardId,
    string HookName,
    string EffectKey,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record DamageCalculatedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    PlayerId TargetPlayer,
    int TargetCharacterSlotIndex,
    int TargetCharacterCardId,
    ElementType Element,
    int BaseDamage,
    int BonusDamage,
    int ReactionBonus,
    int ShieldOrReduction,
    bool IsPiercing,
    int FinalDamage,
    int HpBefore,
    int HpAfter,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record ElementAppliedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    PlayerId TargetPlayer,
    int TargetCharacterSlotIndex,
    int TargetCharacterCardId,
    ElementType Element,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record ElementalReactionTriggeredEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    PlayerId TargetPlayer,
    int TargetCharacterSlotIndex,
    int TargetCharacterCardId,
    ReactionType Reaction,
    ElementType TriggerElement,
    ElementType AuraElement,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record HealingAppliedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    PlayerId TargetPlayer,
    int TargetCharacterSlotIndex,
    int TargetCharacterCardId,
    int Amount,
    int HpBefore,
    int HpAfter,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record EnergyChangedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int CharacterSlotIndex,
    int CharacterCardId,
    int EnergyBefore,
    int EnergyAfter,
    string Reason,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record StatusChangedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    string Action,
    StatusInstance Status,
    int? CharacterSlotIndex = null,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record SummonChangedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    string Action,
    SummonInstance Summon,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record SupportChangedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    string Action,
    SupportInstance Support,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record ChoiceRequestedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    PendingChoice Choice,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record ChoiceSubmittedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    string ChoiceId,
    IReadOnlyList<int> SelectedOptionIds,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record CharacterDefeatedEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    int CharacterSlotIndex,
    int CharacterCardId,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);

public sealed record RoundEndDeclaredEvent(
    int Sequence,
    int SourceCommandSeq,
    int Round,
    GamePhase Phase,
    PlayerId? PlayerSide,
    bool BecameFirstNextRound,
    DateTimeOffset? TimestampUtc = null
) : MatchEvent(Sequence, SourceCommandSeq, Round, Phase, PlayerSide, TimestampUtc);
