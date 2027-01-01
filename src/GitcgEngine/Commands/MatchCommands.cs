using System.Text.Json.Serialization;
using GitcgEngine.Model;

namespace GitcgEngine.Commands;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(StartMatchCommand), "start_match")]
[JsonDerivedType(typeof(ResolveMulliganCommand), "resolve_mulligan")]
[JsonDerivedType(typeof(SelectStartingCharacterCommand), "select_starting_character")]
[JsonDerivedType(typeof(SubmitDiceRollCommand), "submit_dice_roll")]
[JsonDerivedType(typeof(UseSkillCommand), "use_skill")]
[JsonDerivedType(typeof(PlayCardCommand), "play_card")]
[JsonDerivedType(typeof(TuneCardCommand), "tune_card")]
[JsonDerivedType(typeof(SwitchCharacterCommand), "switch_character")]
[JsonDerivedType(typeof(DeclareEndRoundCommand), "declare_end_round")]
[JsonDerivedType(typeof(SelectNextActiveAfterDefeatCommand), "select_next_active_after_defeat")]
[JsonDerivedType(typeof(SubmitChoiceCommand), "submit_choice")]
[JsonDerivedType(typeof(RevealHiddenCardCommand), "reveal_hidden_card")]
[JsonDerivedType(typeof(RevealHiddenDieCommand), "reveal_hidden_die")]
[JsonDerivedType(typeof(SupplyRngOutcomeCommand), "supply_rng_outcome")]
[JsonDerivedType(typeof(UseTechniqueCommand), "use_technique")]
[JsonDerivedType(typeof(ConcedeCommand), "concede")]
public abstract record MatchCommand(DateTimeOffset? TimestampUtc = null);

public sealed record StartMatchCommand(
    string GameVersion,
    RngMode Mode,
    DeckSetup P1Deck,
    DeckSetup P2Deck,
    ulong? Seed = null,
    PlayerId? InitialFirstPlayer = null,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record ResolveMulliganCommand(
    PlayerId Player,
    IReadOnlyList<int> ReplacedCardInstanceIds,
    IReadOnlyList<int>? ReplacementCardIds = null,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record SelectStartingCharacterCommand(
    PlayerId Player,
    int CharacterSlotIndex,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record SubmitDiceRollCommand(
    PlayerId Player,
    IReadOnlyList<DiceType> Dice,
    bool IsReroll = false,
    IReadOnlyList<int>? RerollDieIds = null,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record UseSkillCommand(
    PlayerId Player,
    int SkillIndex,
    IReadOnlyList<int> SpentDieIds,
    int? TargetCharacterSlotIndex = null,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record PlayCardCommand(
    PlayerId Player,
    int HandCardInstanceId,
    IReadOnlyList<int> SpentDieIds,
    int? RevealedCardId = null,
    IReadOnlyList<int>? TargetRefs = null,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record TuneCardCommand(
    PlayerId Player,
    int HandCardInstanceId,
    int ConvertedDieId,
    int? RevealedCardId = null,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record SwitchCharacterCommand(
    PlayerId Player,
    int TargetCharacterSlotIndex,
    IReadOnlyList<int> SpentDieIds,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record DeclareEndRoundCommand(
    PlayerId Player,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record SelectNextActiveAfterDefeatCommand(
    PlayerId Player,
    int CharacterSlotIndex,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record SubmitChoiceCommand(
    PlayerId Player,
    string ChoiceId,
    IReadOnlyList<int> SelectedOptionIds,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record RevealHiddenCardCommand(
    PlayerId Player,
    int CardInstanceId,
    int CardId,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record RevealHiddenDieCommand(
    PlayerId Player,
    int DieId,
    DiceType ActualType,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record SupplyRngOutcomeCommand(
    PlayerId? Player = null,
    IReadOnlyList<int>? QueuedDrawCardIds = null,
    IReadOnlyList<DiceType>? QueuedDiceRoll = null,
    int? QueuedChoiceIndex = null,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record UseTechniqueCommand(
    PlayerId Player,
    IReadOnlyList<int> SpentDieIds,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);

public sealed record ConcedeCommand(
    PlayerId Player,
    DateTimeOffset? TimestampUtc = null
) : MatchCommand(TimestampUtc);
