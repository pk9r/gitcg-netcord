using GitcgEngine.Model;
using Xunit;

namespace GitcgEngine.Tests;

public sealed class MaybeKnownAndModelTests
{
    [Fact]
    public void MaybeKnown_Known_ExposesValueAndMaps()
    {
        var card = MaybeKnown<int>.Known(332004);

        Assert.True(card.IsKnown);
        Assert.True(card.TryGetValue(out var id));
        Assert.Equal(332004, id);
        Assert.Equal(332004, card.GetValueOrDefault(-1));
        Assert.Equal("332004", card.ToString());
        Assert.Equal(MaybeKnown<string>.Known("332004"), card.Map(v => v.ToString()));
    }

    [Fact]
    public void MaybeKnown_Unknown_UsesFallbackAndQuestionMark()
    {
        var card = MaybeKnown<int>.Unknown;

        Assert.False(card.IsKnown);
        Assert.False(card.TryGetValue(out _));
        Assert.Equal(-1, card.GetValueOrDefault(-1));
        Assert.Equal("?", card.ToString());
        Assert.Equal(MaybeKnown<string>.Unknown, card.Map(v => v.ToString()));
    }

    [Fact]
    public void GameConstants_MatchOfficialGitcgLimits()
    {
        Assert.Equal(3, GameConstants.DeckRoleCount);
        Assert.Equal(30, GameConstants.DeckActionCount);
        Assert.Equal(5, GameConstants.OpeningHandSize);
        Assert.Equal(8, GameConstants.RoundDiceCount);
        Assert.Equal(10, GameConstants.MaxHandSize);
        Assert.Equal(4, GameConstants.MaxSummons);
        Assert.Equal(4, GameConstants.MaxSupports);
        Assert.Equal(15, GameConstants.MaxRounds);
    }

    [Theory]
    [InlineData(2, 30, "INVALID_ROLE_COUNT")]
    [InlineData(4, 30, "INVALID_ROLE_COUNT")]
    [InlineData(3, 29, "INVALID_ACTION_COUNT")]
    [InlineData(3, 31, "INVALID_ACTION_COUNT")]
    public void DeckSetup_RejectsInvalidCounts(int roles, int actions, string expectedError)
    {
        var deck = new DeckSetup(
            RoleCardIds: Enumerable.Range(1101, roles).ToArray(),
            ActionCardIds: Enumerable.Range(332001, actions).ToArray()
        );

        Assert.False(deck.IsValid(out var code, out var message));
        Assert.Equal(expectedError, code);
        Assert.False(string.IsNullOrWhiteSpace(message));
    }

    [Fact]
    public void DeckSetup_RejectsNonPositiveCardId()
    {
        var deck = new DeckSetup(
            RoleCardIds: [1104, 0, 1402],
            ActionCardIds: Enumerable.Range(332001, 30).ToArray()
        );

        Assert.False(deck.IsValid(out var code, out _));
        Assert.Equal("INVALID_CARD_ID", code);
    }

    [Fact]
    public void PlayerId_Opponent_ReturnsOtherPlayer()
    {
        Assert.Equal(PlayerId.P2, PlayerId.P1.Opponent());
        Assert.Equal(PlayerId.P1, PlayerId.P2.Opponent());
    }
}
