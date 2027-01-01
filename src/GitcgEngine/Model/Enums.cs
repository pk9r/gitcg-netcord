namespace GitcgEngine.Model;

public enum PlayerId
{
    P1,
    P2
}

public static class PlayerIdExtensions
{
    public static PlayerId Opponent(this PlayerId player) =>
        player == PlayerId.P1 ? PlayerId.P2 : PlayerId.P1;
}

public enum ElementType
{
    None,
    Physical,
    Cryo,
    Hydro,
    Pyro,
    Electro,
    Anemo,
    Geo,
    Dendro
}

public enum DiceType
{
    Omni,
    Cryo,
    Hydro,
    Pyro,
    Electro,
    Anemo,
    Geo,
    Dendro,
    Unknown
}

public enum GamePhase
{
    Setup,
    Mulligan,
    SelectStartingCharacter,
    RollPhase,
    ActionPhase,
    EndPhase,
    Finished
}

public enum SkillType
{
    NormalAttack,
    ElementalSkill,
    ElementalBurst,
    Passive
}

public enum ActionCardType
{
    Event,
    Support,
    Equipment,
    Talent,
    Weapon,
    Artifact,
    Food,
    Location,
    Companion,
    Item,
    ElementalResonance,
    ArcaneLegend
}

public enum ReactionType
{
    None,
    Melt,
    Vaporize,
    Overloaded,
    Superconduct,
    ElectroCharged,
    Frozen,
    Swirl,
    Crystallize,
    Bloom,
    Quicken,
    Burning
}

public enum RngMode
{
    Simulated,
    External
}

public enum PlungingStatus
{
    None,
    Ready
}

public enum ChoiceKind
{
    None,
    CardFromOptions,
    DiscardFromHand,
    TargetCharacter,
    TargetSummon,
    TargetSupport,
    DiceSelection,
    ElementSelection
}

public enum TargetKind
{
    None,
    OwnCharacter,
    OwnActiveCharacter,
    OwnStandbyCharacter,
    OpponentCharacter,
    OpponentActiveCharacter,
    OwnSummon,
    OpponentSummon,
    OwnSupport,
    OpponentSupport,
    HandCard
}

public enum CounterKind
{
    Usage,
    DurationRounds,
    Stack
}
