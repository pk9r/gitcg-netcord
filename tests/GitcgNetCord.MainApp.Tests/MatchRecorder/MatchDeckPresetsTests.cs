using GitcgNetCord.MainApp.Infrastructure.MatchRecorder;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.MatchRecorder;

public sealed class MatchDeckPresetsTests
{
    [Fact]
    public void BuiltInPresets_IncludeFurinaAndFourMvpDecks_WithUniqueCodes()
    {
        Assert.Equal(5, MatchDeckPresets.All.Count);
        Assert.Equal(5, MatchDeckPresets.All.Select(p => p.SharingCode).Distinct(StringComparer.Ordinal).Count());
        Assert.All(MatchDeckPresets.All, p =>
        {
            Assert.Equal(3, p.RoleCardIds.Count);
            Assert.Equal(68, p.SharingCode.Length);
        });
        Assert.Contains(MatchDeckPresets.All, p => p.RoleCardIds.Contains(1211) && p.RoleCardIds.Contains(1614) && p.RoleCardIds.Contains(1612));
    }

    [Fact]
    public void MatchSetupPrefs_WithUsedDeck_DeduplicatesOrdersNewestFirstAndCapsAtTen()
    {
        var prefs = new MatchSetupPrefs();
        var now = DateTimeOffset.UtcNow;

        for (var i = 0; i < 12; i++)
        {
            prefs = prefs.WithUsedDeck(
                isPlayer1: i % 2 == 0,
                sharingCode: $"CODE-{i}",
                label: $"Deck {i}",
                roleCardIds: [1614, 1211, 1612],
                actionCardIds: Enumerable.Repeat(332004, 30).ToArray(),
                nowUtc: now.AddMinutes(i)
            );
        }

        Assert.Equal(MatchSetupPrefs.MaxRecentDecks, prefs.EffectiveRecentDecks.Count);
        Assert.Equal("CODE-11", prefs.EffectiveRecentDecks[0].SharingCode);
        Assert.Equal("CODE-10", prefs.LastP1SharingCode);
        Assert.Equal("CODE-11", prefs.LastP2SharingCode);

        // Re-using an existing code moves it to the top without duplicating
        prefs = prefs.WithUsedDeck(true, "CODE-5", "Deck 5 Updated", [1614, 1211, 1612], Enumerable.Repeat(332004, 30).ToArray(), now.AddHours(1));
        Assert.Equal(MatchSetupPrefs.MaxRecentDecks, prefs.EffectiveRecentDecks.Count);
        Assert.Equal("CODE-5", prefs.EffectiveRecentDecks[0].SharingCode);
        Assert.Equal("Deck 5 Updated", prefs.EffectiveRecentDecks[0].Label);
        Assert.Equal("CODE-5", prefs.LastP1SharingCode);
        Assert.Equal("CODE-11", prefs.LastP2SharingCode);
    }
}
