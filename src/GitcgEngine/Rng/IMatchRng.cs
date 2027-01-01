using GitcgEngine.Model;

namespace GitcgEngine.Rng;

/// <summary>
/// Injectable randomness boundary allowing the engine to run either deterministically
/// from a seed (Simulated) or from externally recorded/observed outcomes (External).
/// </summary>
public interface IMatchRng
{
    RngMode Mode { get; }

    IReadOnlyList<DiceType> RollDice(PlayerId player, int count);

    MaybeKnown<int> NextDrawCardId(PlayerId player);

    int? ChooseIndex(string reason, int exclusiveMax);

    void Shuffle<T>(IList<T> items);
}
