namespace GitcgEngine.Model;

public sealed record CardInstance(
    int InstanceId,
    MaybeKnown<int> CardId,
    int CostReduction = 0,
    bool HasEmpowerment = false,
    int ElectricShockStacks = 0,
    bool IsGenerated = false,
    string? OriginKey = null
);

public sealed record DieInstance(
    int DieId,
    DiceType Type
);

public sealed record DeckSetup(
    IReadOnlyList<int> RoleCardIds,
    IReadOnlyList<int> ActionCardIds,
    bool IsActionOrderKnown = false
)
{
    public bool IsValid(out string? errorCode, out string? errorMessage)
    {
        if (RoleCardIds is null || RoleCardIds.Count != GameConstants.DeckRoleCount)
        {
            errorCode = "INVALID_ROLE_COUNT";
            errorMessage = $"Deck must contain exactly {GameConstants.DeckRoleCount} role cards.";
            return false;
        }

        if (ActionCardIds is null || ActionCardIds.Count != GameConstants.DeckActionCount)
        {
            errorCode = "INVALID_ACTION_COUNT";
            errorMessage = $"Deck must contain exactly {GameConstants.DeckActionCount} action cards.";
            return false;
        }

        if (RoleCardIds.Any(id => id <= 0) || ActionCardIds.Any(id => id <= 0))
        {
            errorCode = "INVALID_CARD_ID";
            errorMessage = "Card IDs in a deck must be positive integers.";
            return false;
        }

        errorCode = null;
        errorMessage = null;
        return true;
    }
}

public sealed record CounterState(
    CounterKind Kind,
    int Value
);

public sealed record StatusInstance(
    int InstanceId,
    int SourceCardId,
    string StatusKey,
    CounterState? Counter = null,
    int? Value = null
);

public sealed record SummonInstance(
    int InstanceId,
    int SourceCardId,
    string SummonKey,
    ElementType Element,
    CounterState? Counter = null,
    int? EffectValue = null
);

public sealed record SupportInstance(
    int InstanceId,
    int SourceCardId,
    string SupportKey,
    CounterState? Counter = null
);

public sealed record PreparedSkillState(
    int CharacterCardId,
    int SkillIndex,
    int RemainingTurns,
    string? SkillKey = null
);

public sealed record PendingChoice(
    string ChoiceId,
    PlayerId Player,
    ChoiceKind Kind,
    int MinSelections,
    int MaxSelections,
    IReadOnlyList<int> OptionIds,
    string? PromptKey = null
);

public sealed record CharacterState(
    int SlotIndex,
    int CardId,
    int Hp,
    int MaxHp,
    int Energy,
    int MaxEnergy,
    IReadOnlyList<ElementType> AppliedElements,
    int? WeaponCardId = null,
    int? ArtifactCardId = null,
    bool HasTalentEquipped = false,
    bool IsFullThisRound = false,
    IReadOnlyList<StatusInstance>? Statuses = null,
    PreparedSkillState? PreparedSkill = null,
    bool IsDefeated = false,
    int? TalentCardId = null,
    int? TechniqueCardId = null,
    int TechniqueUsages = 0,
    ElementType? AbsorbedElement = null,
    IReadOnlyList<ElementType>? PreviouslyAbsorbedElements = null,
    int? FightingSpirit = null,
    ElementType? InfusedElement = null
)
{
    public IReadOnlyList<StatusInstance> EffectiveStatuses => Statuses ?? [];

    public IReadOnlyList<ElementType> EffectivePreviouslyAbsorbed => PreviouslyAbsorbedElements ?? [];

    public static CharacterState CreateInitial(
        int slotIndex,
        int cardId,
        int maxHp = GameConstants.DefaultCharacterMaxHp,
        int maxEnergy = GameConstants.DefaultCharacterMaxEnergy
    ) => new(
        SlotIndex: slotIndex,
        CardId: cardId,
        Hp: maxHp,
        MaxHp: maxHp,
        Energy: 0,
        MaxEnergy: maxEnergy,
        AppliedElements: [],
        Statuses: []
    );
}

public sealed record EndPhaseResumeState(
    PlayerId FirstOrder,
    int Stage,
    int OwnerIndex,
    IReadOnlyList<int>? RemainingIds = null
);

public sealed record PlayerState(
    PlayerId Id,
    int ActiveCharacterIndex,
    IReadOnlyList<CharacterState> Characters,
    IReadOnlyList<CardInstance> Hand,
    IReadOnlyList<CardInstance> Deck,
    IReadOnlyList<CardInstance> DiscardPile,
    IReadOnlyList<DieInstance> Dice,
    IReadOnlyList<SummonInstance> Summons,
    IReadOnlyList<SupportInstance> Supports,
    IReadOnlyList<StatusInstance> TeamStatuses,
    bool HasCompletedMulligan = false,
    bool HasSelectedStartingCharacter = false,
    bool HasDeclaredRoundEnd = false,
    bool UsedArcaneLegend = false,
    int RerollsRemaining = GameConstants.DefaultRerollsPerRollPhase,
    bool HasRolledThisRound = false,
    IReadOnlyList<string>? UsedThisRoundKeys = null,
    int CardsPlayedThisRound = 0,
    int LunarReactionsTriggered = 0,
    int DiscardedSupportsCount = 0,
    int DiscardedSummonsCount = 0,
    int OpponentSwitchesTotal = 0,
    int GamblersEarringsTriggers = 0,
    IReadOnlyList<int>? InitialDeckActionCardIds = null,
    int InitialTalentCount = 0,
    bool CanChargedThisAction = false,
    PlungingStatus PlungingStatus = PlungingStatus.None
)
{
    public IReadOnlyList<string> EffectiveUsedThisRoundKeys => UsedThisRoundKeys ?? [];

    public IReadOnlyList<int> EffectiveInitialDeckActionCardIds => InitialDeckActionCardIds ?? [];

    public bool HasUsedThisRound(string key) =>
        EffectiveUsedThisRoundKeys.Contains(key, StringComparer.Ordinal);
}

public sealed record GameState(
    string GameVersion,
    RngMode RngMode,
    ulong? Seed,
    int Round,
    GamePhase Phase,
    PlayerId ActivePlayer,
    PlayerId? FirstPlayerNextRound,
    PlayerState P1,
    PlayerState P2,
    PendingChoice? PendingChoice = null,
    PlayerId? PendingDefeatSwitchPlayer = null,
    bool PendingTurnPassAfterDefeatSwitch = false,
    EndPhaseResumeState? PendingEndPhaseResume = null,
    PlayerId? Winner = null,
    string? EndReason = null,
    int NextInstanceId = 1,
    int NextEventSequence = 1,
    int LastAcceptedCommandSequence = 0
)
{
    public PlayerState GetPlayer(PlayerId player) => player == PlayerId.P1 ? P1 : P2;

    public GameState WithPlayer(PlayerState updated) =>
        updated.Id == PlayerId.P1 ? this with { P1 = updated } : this with { P2 = updated };

    public static GameState Empty(string gameVersion = "uninitialized", RngMode mode = RngMode.External, ulong? seed = null) =>
        new(
            GameVersion: gameVersion,
            RngMode: mode,
            Seed: seed,
            Round: 0,
            Phase: GamePhase.Setup,
            ActivePlayer: PlayerId.P1,
            FirstPlayerNextRound: null,
            P1: new PlayerState(PlayerId.P1, -1, [], [], [], [], [], [], [], []),
            P2: new PlayerState(PlayerId.P2, -1, [], [], [], [], [], [], [], [])
        );
}
