using GitcgEngine.Events;
using GitcgEngine.Model;

namespace GitcgEngine.Engine;

public sealed record DiceCost(
    int MatchingElement = 0,
    ElementType FixedElement = ElementType.None,
    int SameElement = 0,
    int Unaligned = 0
)
{
    public int TotalDice => MatchingElement + SameElement + Unaligned;

    public static DiceCost Zero { get; } = new();

    public static DiceCost Any(int count) => new(Unaligned: count);

    public static DiceCost Aligned(ElementType element, int matching, int unaligned = 0) =>
        new(MatchingElement: matching, FixedElement: element, Unaligned: unaligned);
}

public sealed record DamageRequest(
    PlayerId? Attacker,
    PlayerId TargetPlayer,
    int TargetCharacterSlotIndex,
    ElementType Element,
    int BaseAmount,
    bool IsPiercing = false,
    int? SourceCardId = null,
    bool AllowBonusModifiers = true,
    bool IsSummonDamage = false,
    bool IsSkillDamage = false,
    bool IsNormalAttack = false
);

public sealed record SkillExecutionSpec(
    SkillType SkillType,
    DiceCost Cost,
    int EnergyCost = 0,
    int EnergyGain = 1,
    Action<RuleExecutionContext>? Resolve = null
);

public sealed record ActionCardExecutionSpec(
    ActionCardType CardType,
    DiceCost Cost,
    bool IsFastAction = true,
    bool DiscardOnPlay = true,
    Action<RuleExecutionContext>? Resolve = null,
    bool IsTeamFood = false
);

public sealed class RuleExecutionContext
{
    public required GameState State { get; set; }
    public required PlayerId Player { get; init; }
    public required int CommandSeq { get; init; }
    public DateTimeOffset? TimestampUtc { get; init; }
    public required List<MatchEvent> EmittedEvents { get; init; }
    public required CombatPipeline Combat { get; init; }
    public required TriggerBus Triggers { get; init; }
    public IReadOnlyList<int> TargetRefs { get; init; } = [];
    public int? SourceCardId { get; init; }
    public int? TargetCharacterSlotIndex { get; init; }
    public int? PlayedCardInstanceId { get; init; }
    public SkillType? CurrentSkillType { get; init; }
    public bool OverridePassTurn { get; set; }
    public bool ForceFastAction { get; set; }
    public bool SuppressDefaultSkillResolution { get; set; }
    public int ExtraDiceCostReduction { get; set; }
    public bool SkipDefaultTurnPass { get; set; }
    public GitcgEngine.Rng.IMatchRng? Rng { get; init; }
    public IMatchRuleProvider? RuleProvider { get; init; }

    public void Emit(Func<int, MatchEvent> factory)
    {
        var seq = State.NextEventSequence;
        EmittedEvents.Add(factory(seq));
        State = State with { NextEventSequence = seq + 1 };
    }
}

/// <summary>
/// Minimal seam allowing Phase 3 card packs to supply character elements, skill definitions,
/// action card definitions, choice continuations, and trigger registrations without modifying MatchEngine.
/// </summary>
public interface IMatchRuleProvider
{
    ElementType? GetCharacterElement(int characterCardId) => null;

    int? GetCharacterMaxHp(int characterCardId) => null;

    int? GetCharacterMaxEnergy(int characterCardId) => null;

    SkillExecutionSpec? GetSkill(int characterCardId, int skillIndex) => null;

    ActionCardExecutionSpec? GetActionCard(int cardId) => null;

    IReadOnlyList<SkillExecutionSpec> GetCharacterSkills(int characterCardId) => [];

    IReadOnlyList<string> GetCharacterTags(int characterCardId) => [];

    bool IsTalentCard(int cardId) => GetActionCard(cardId)?.CardType == ActionCardType.Talent;

    bool IsCardType(int cardId, ActionCardType type) => GetActionCard(cardId)?.CardType == type;

    bool ValidateDeck(DeckSetup deck, out string? errorCode, out string? errorMessage)
    {
        errorCode = null;
        errorMessage = null;
        return true;
    }

    bool CanPlayActionCard(GameState state, PlayerId playerId, int cardId, IReadOnlyList<int>? targetRefs, out string? errorCode, out string? errorMessage)
    {
        errorCode = null;
        errorMessage = null;
        return true;
    }

    DiceCost? GetSkillCostOverride(CharacterState character, int skillIndex) => null;

    DiceCost? GetTechniqueCost(int techniqueCardId) => null;

    bool CanUseTechnique(GameState state, PlayerId playerId, int characterSlotIndex, int techniqueCardId, out string? errorCode, out string? errorMessage)
    {
        errorCode = null;
        errorMessage = null;
        return true;
    }

    void ExecuteSummonEndPhase(RuleExecutionContext context, PlayerId owner, SummonInstance summon) { }

    void OnTechniqueDepleted(RuleExecutionContext context, int characterSlotIndex, int techniqueCardId) { }

    void OnSummonDisposedAtZeroUsage(RuleExecutionContext context, PlayerId owner, SummonInstance summon) { }

    bool ResolvePreparedSkill(RuleExecutionContext context, int characterSlotIndex, PreparedSkillState prepared) => false;

    void ResolveTechnique(RuleExecutionContext context, int characterSlotIndex, int techniqueCardId) { }

    void OnMatchStarted(RuleExecutionContext context) { }

    void RegisterTriggers(TriggerBus triggerBus) { }

    void ResolveChoice(RuleExecutionContext context, PendingChoice choice, IReadOnlyList<int> selectedOptionIds) { }
}
