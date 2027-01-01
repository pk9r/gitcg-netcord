using GitcgEngine.Model;
using GitcgEngine.Rng;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class RngTests
{
    [Fact]
    public void SeededMatchRng_SameSeed_ProducesIdenticalSequence()
    {
        var rng1 = new SeededMatchRng(123456789UL);
        var rng2 = new SeededMatchRng(123456789UL);

        Assert.Equal(rng1.RollDice(PlayerId.P1, 8), rng2.RollDice(PlayerId.P1, 8));
        Assert.Equal(rng1.ChooseIndex("first", 2), rng2.ChooseIndex("first", 2));

        var list1 = Enumerable.Range(1, 30).ToList();
        var list2 = Enumerable.Range(1, 30).ToList();
        rng1.Shuffle(list1);
        rng2.Shuffle(list2);

        Assert.Equal(list1, list2);
    }

    [Fact]
    public void SeededMatchRng_DifferentSeeds_ProduceDifferentShuffles()
    {
        var rng1 = new SeededMatchRng(1UL);
        var rng2 = new SeededMatchRng(2UL);

        var list1 = Enumerable.Range(1, 30).ToList();
        var list2 = Enumerable.Range(1, 30).ToList();
        rng1.Shuffle(list1);
        rng2.Shuffle(list2);

        Assert.NotEqual(list1, list2);
    }

    [Fact]
    public void SeededMatchRng_RollDice_NeverProducesUnknown()
    {
        var rng = new SeededMatchRng(42UL);
        var dice = rng.RollDice(PlayerId.P1, 200);

        Assert.DoesNotContain(DiceType.Unknown, dice);
    }

    [Fact]
    public void ExternalMatchRng_ConsumesQueuedValuesAndFallsBackToUnknown()
    {
        var rng = new ExternalMatchRng();
        rng.EnqueueDraws(PlayerId.P1, [332004, 332001]);
        rng.EnqueueDiceRoll(PlayerId.P1, [DiceType.Pyro, DiceType.Omni]);
        rng.EnqueueChoiceIndex(1);

        Assert.Equal(MaybeKnown<int>.Known(332004), rng.NextDrawCardId(PlayerId.P1));
        Assert.Equal(MaybeKnown<int>.Known(332001), rng.NextDrawCardId(PlayerId.P1));
        Assert.Equal(MaybeKnown<int>.Unknown, rng.NextDrawCardId(PlayerId.P1));
        Assert.Equal(MaybeKnown<int>.Unknown, rng.NextDrawCardId(PlayerId.P2));

        Assert.Equal([DiceType.Pyro, DiceType.Omni, DiceType.Unknown], rng.RollDice(PlayerId.P1, 3));
        Assert.Equal([DiceType.Unknown, DiceType.Unknown], rng.RollDice(PlayerId.P1, 2));

        Assert.Equal(1, rng.ChooseIndex("coin", 2));
        Assert.Null(rng.ChooseIndex("coin", 2));
    }

    [Fact]
    public void ExternalMatchRng_Shuffle_PreservesOrder()
    {
        var rng = new ExternalMatchRng();
        var list = Enumerable.Range(1, 10).ToList();
        rng.Shuffle(list);

        Assert.Equal(Enumerable.Range(1, 10).ToList(), list);
    }
}
