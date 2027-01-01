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
    OnBeforeDiceSpend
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
    public ElementType Element { get; init; } = ElementType.None;
    public ReactionType Reaction { get; init; } = ReactionType.None;
    public bool IsPiercing { get; init; }
    public int DamageModifier { get; set; }
    public int ShieldReduction { get; set; }
    public int DiceCostReduction { get; set; }
    public bool IsFastAction { get; set; }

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
