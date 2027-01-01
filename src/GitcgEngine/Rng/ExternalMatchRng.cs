using GitcgEngine.Model;

namespace GitcgEngine.Rng;

/// <summary>
/// RNG implementation that consumes externally supplied recorded outcomes and yields
/// explicit unknown placeholders whenever an outcome has not been observed yet.
/// </summary>
public sealed class ExternalMatchRng : IMatchRng
{
    private readonly Queue<int> _p1Draws = new();
    private readonly Queue<int> _p2Draws = new();
    private readonly Queue<IReadOnlyList<DiceType>> _p1DiceRolls = new();
    private readonly Queue<IReadOnlyList<DiceType>> _p2DiceRolls = new();
    private readonly Queue<int> _choiceIndexes = new();

    public RngMode Mode => RngMode.External;

    public void EnqueueDraws(PlayerId player, IEnumerable<int> cardIds)
    {
        ArgumentNullException.ThrowIfNull(cardIds);
        var queue = GetDrawQueue(player);
        foreach (var id in cardIds)
        {
            queue.Enqueue(id);
        }
    }

    public void EnqueueDiceRoll(PlayerId player, IReadOnlyList<DiceType> dice)
    {
        ArgumentNullException.ThrowIfNull(dice);
        GetDiceQueue(player).Enqueue(dice.ToArray());
    }

    public void EnqueueChoiceIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        _choiceIndexes.Enqueue(index);
    }

    public IReadOnlyList<DiceType> RollDice(PlayerId player, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var queue = GetDiceQueue(player);
        if (queue.Count > 0)
        {
            var queued = queue.Dequeue();
            if (queued.Count == count)
            {
                return queued;
            }

            var padded = new DiceType[count];
            for (var i = 0; i < count; i++)
            {
                padded[i] = i < queued.Count ? queued[i] : DiceType.Unknown;
            }

            return padded;
        }

        var unknowns = new DiceType[count];
        Array.Fill(unknowns, DiceType.Unknown);
        return unknowns;
    }

    public MaybeKnown<int> NextDrawCardId(PlayerId player)
    {
        var queue = GetDrawQueue(player);
        return queue.Count > 0
            ? MaybeKnown<int>.Known(queue.Dequeue())
            : MaybeKnown<int>.Unknown;
    }

    public int? ChooseIndex(string reason, int exclusiveMax)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(exclusiveMax);
        if (_choiceIndexes.Count == 0)
        {
            return null;
        }

        var index = _choiceIndexes.Dequeue();
        return Math.Clamp(index, 0, exclusiveMax - 1);
    }

    public void Shuffle<T>(IList<T> items)
    {
        // External recordings preserve explicit slot ordering rather than shuffling.
    }

    private Queue<int> GetDrawQueue(PlayerId player) => player == PlayerId.P1 ? _p1Draws : _p2Draws;

    private Queue<IReadOnlyList<DiceType>> GetDiceQueue(PlayerId player) =>
        player == PlayerId.P1 ? _p1DiceRolls : _p2DiceRolls;
}
