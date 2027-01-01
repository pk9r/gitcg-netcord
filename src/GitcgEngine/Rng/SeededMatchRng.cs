using GitcgEngine.Model;

namespace GitcgEngine.Rng;

/// <summary>
/// Platform-independent deterministic PRNG backed by SplitMix64 (no System.Random dependency).
/// </summary>
public sealed class SeededMatchRng(ulong seed) : IMatchRng
{
    private static readonly DiceType[] ConcreteDiceTypes =
    [
        DiceType.Omni,
        DiceType.Cryo,
        DiceType.Hydro,
        DiceType.Pyro,
        DiceType.Electro,
        DiceType.Anemo,
        DiceType.Geo,
        DiceType.Dendro
    ];

    private ulong _state = seed;

    public RngMode Mode => RngMode.Simulated;

    public ulong Seed { get; } = seed;

    public ulong NextUInt64()
    {
        var z = _state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    public int NextInt(int exclusiveMax)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(exclusiveMax);

        var bound = (ulong)exclusiveMax;
        var threshold = (0UL - bound) % bound;

        while (true)
        {
            var r = NextUInt64();
            if (r >= threshold)
            {
                return (int)(r % bound);
            }
        }
    }

    public IReadOnlyList<DiceType> RollDice(PlayerId player, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        var result = new DiceType[count];
        for (var i = 0; i < count; i++)
        {
            result[i] = ConcreteDiceTypes[NextInt(ConcreteDiceTypes.Length)];
        }

        return result;
    }

    public MaybeKnown<int> NextDrawCardId(PlayerId player) => MaybeKnown<int>.Unknown;

    public int? ChooseIndex(string reason, int exclusiveMax) => NextInt(exclusiveMax);

    public void Shuffle<T>(IList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = NextInt(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
