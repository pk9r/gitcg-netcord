using GitcgEngine.Engine;
using GitcgEngine.Model;

namespace GitcgEngine.Cards;

public sealed record SkillDefinition(
    int Index,
    SkillType Type,
    string CanonicalKey,
    string Name,
    DiceCost Cost,
    int EnergyCost = 0,
    int EnergyGain = 1
);

public sealed record RoleCardDefinition(
    int CardId,
    string GameVersion,
    string CanonicalKey,
    string Name,
    ElementType Element,
    int MaxHp,
    int MaxEnergy,
    IReadOnlyList<string> Tags,
    IReadOnlyList<SkillDefinition> Skills,
    bool IsEffectVerified = true,
    string? Notes = null
);

public sealed record ActionCardDefinition(
    int CardId,
    string GameVersion,
    string CanonicalKey,
    string Name,
    ActionCardType CardType,
    IReadOnlyList<string> Tags,
    DiceCost Cost,
    int EnergyCost = 0,
    bool IsFastAction = true,
    bool DiscardOnPlay = true,
    bool RequiresTarget = false,
    TargetKind TargetKind = TargetKind.None,
    bool IsEffectVerified = true,
    string? Notes = null
);

public sealed record RoleMetadataPack(
    string GameVersion,
    IReadOnlyList<RoleCardDefinition> Roles
);

public sealed record ActionMetadataPack(
    string GameVersion,
    IReadOnlyList<ActionCardDefinition> Actions
);
