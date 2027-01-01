using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Engine;

public enum TriggerHook
{
    OnRoundStart,
    OnActionPhaseStart,
    OnBeforeSkill,
    OnAfterSkill,
    OnBeforeCardPlay,
    OnAfterCardPlay,
    OnBeforeSwitch,
    OnAfterSwitch,
    OnModifyOutgoingDamage,
    OnModifyIncomingDamage,
    OnAfterReaction,
    OnEndPhase,
    OnCharacterDefeated,
    OnBeforeDiceSpend,
    OnBeforeDeclareEndRound,
    OnAfterDiceRoll,
    OnCardDiscarded,
    OnCharacterDamaged,
    OnDiceGenerated,
    OnCardAddedToHand,
    OnSummonCreated,
    OnSummonDiscarded,
    OnSupportDiscarded,
    OnBeforeCardTune,
    OnBeforeCharacterAction,
    OnReactionOverride,
    OnBeforeEnergyChange,
    OnConvertDamageElement,
    OnCharacterHealed
}

public enum DiceSpendKind
{
    None,
    Skill,
    Card,
    Switch,
    Technique
}

public sealed class TriggerContext
{
    public required TriggerHook Hook { get; init; }
    public required GameState State { get; set; }
    public required List<MatchEvent> EmittedEvents { get; init; }
    public required int CommandSeq { get; init; }
    public DateTimeOffset? TimestampUtc { get; init; }
    public PlayerId? Player { get; init; }
    public PlayerId? TargetPlayer { get; init; }
    public int? TargetCharacterSlotIndex { get; init; }
    public int? CharacterSlotIndex { get; init; }
    public ElementType Element { get; init; } = ElementType.None;
    public ElementType AuraElement { get; init; } = ElementType.None;
    public ReactionType Reaction { get; init; } = ReactionType.None;
    public ReactionType? OverrideReaction { get; set; }
    public string? CustomReactionKey { get; set; }
    public ElementType SwirledElement { get; init; } = ElementType.None;
    public bool IsPiercing { get; init; }
    public int DamageModifier { get; set; }
    public int ShieldReduction { get; set; }
    public int DiceCostReduction { get; set; }
    public int UnalignedReduction { get; set; }
    public bool IsFastAction { get; set; }
    public DiceSpendKind SpendKind { get; init; } = DiceSpendKind.None;
    public SkillType? SkillType { get; init; }
    public int? SkillIndex { get; init; }
    public ActionCardType? CardType { get; init; }
    public int? CardId { get; init; }
    public int? CardInstanceId { get; init; }
    public int OriginalDiceCost { get; init; }
    public int? EffectiveDiceCost { get; init; }
    public bool IsDryRun { get; init; }
    public bool IsSkillAction { get; init; }
    public bool IsForcedSwitch { get; init; }
    public bool IsSummonDamage { get; init; }
    public bool ConvertPhysicalToElement { get; set; }
    public ElementType ConvertedElement { get; set; } = ElementType.None;
    public bool SuppressEnergyGain { get; set; }
    public int FinalDamageDealt { get; init; }
    public bool WasReactionTriggered { get; init; }
    public bool WasPhysicalOrPiercingOrReaction { get; init; }
    public int GeneratedDiceCount { get; init; }
    public CardInstance? DiscardedCard { get; init; }
    public CardInstance? AddedCard { get; init; }
    public string? DiscardReason { get; init; }
    public string? SummonKey { get; init; }
    public DiceType? OverrideTuneType { get; set; }
    public bool HasSkillBonusFlag { get; set; }
    public int BonusPiercingToLowest { get; set; }
    public bool ReplaceDefaultReactionSecondary { get; set; }
    public IReadOnlyList<int>? ForcedDiceTypesCount { get; set; }
    public CombatPipeline? Combat { get; init; }
    public TriggerBus? Triggers { get; init; }
    public GitcgEngine.Rng.IMatchRng? Rng { get; init; }
    public IMatchRuleProvider? RuleProvider { get; init; }

    public void Emit(Func<int, MatchEvent> factory)
    {
        var seq = State.NextEventSequence;
        EmittedEvents.Add(factory(seq));
        State = State with { NextEventSequence = seq + 1 };
    }
}

public sealed record TriggerRegistration(
    TriggerHook Hook,
    int Priority,
    string Key,
    int Sequence,
    Action<TriggerContext> Handler
);

public sealed class TriggerBus
{
    private readonly List<TriggerRegistration> _registrations = [];
    private int _nextSequence = 1;

    public void Register(TriggerHook hook, string key, Action<TriggerContext> handler, int priority = 100)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _registrations.Add(new TriggerRegistration(hook, priority, key, _nextSequence++, handler));
    }

    public void Clear()
    {
        _registrations.Clear();
        _nextSequence = 1;
    }

    public void Fire(TriggerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var matching = _registrations
            .Where(r => r.Hook == context.Hook)
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.Sequence)
            .ToArray();

        foreach (var reg in matching)
        {
            reg.Handler(context);
        }
    }
}
