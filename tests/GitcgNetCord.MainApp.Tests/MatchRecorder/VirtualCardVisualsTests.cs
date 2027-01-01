using GitcgEngine.Cards.Packs;
using GitcgNetCord.MainApp.Infrastructure.MatchRecorder;
using Xunit;

namespace GitcgNetCord.MainApp.Tests.MatchRecorder;

public sealed class VirtualCardVisualsTests
{
    [Fact]
    public void AllSeventeenVirtualCards_HaveParentFallbackAndOfficialIdMapping()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var loc = new MatchRecorderLocalization(registry);

        // Seed parent icons simulating HoYoLAB warmup
        var parentIds = VirtualCardVisuals.ByCardId.Values.Select(v => v.ParentCardId).Distinct().ToArray();
        foreach (var pid in parentIds)
        {
            loc.SeedIconForTest(pid, $"https://example.invalid/card/{pid}.png");
        }

        Assert.Equal(18, VirtualCardVisuals.ByCardId.Count);
        foreach (var id in VirtualCardVisuals.ByCardId.Keys)
        {
            Assert.NotInRange(id, 900000, 900099);
            var visual = loc.ResolveCardVisual(id);
            Assert.True(visual.IsToken);
            Assert.Equal(id, visual.CardId);
            Assert.NotNull(visual.ImageUrl);
            Assert.NotNull(visual.FallbackImageUrl);
            Assert.Equal(visual.ImageUrl ?? visual.FallbackImageUrl, loc.GetCardImageUrl(id));
        }

        // Silver Capybara uses official Wiki art primary + Master Adventurer fallback + Official HoYo ID 116149
        var capy = loc.ResolveCardVisual(MvpCurrentPack.SilverCapybaraCardId);
        Assert.Equal(116149, MvpCurrentPack.SilverCapybaraCardId);
        Assert.Equal(116149, capy.CardId);
        Assert.Contains("Silver_Capybara_Event_Card.png", capy.ImageUrl);
        Assert.Equal("https://example.invalid/card/216141.png", capy.FallbackImageUrl);

        // Once a future static asset mirror caches 116149 directly, it automatically overrides the Wiki URL
        loc.SeedIconForTest(116149, "https://mirror.invalid/116149.png");
        var mirrored = loc.ResolveCardVisual(MvpCurrentPack.SilverCapybaraCardId);
        Assert.Equal("https://mirror.invalid/116149.png", mirrored.ImageUrl);
    }

    [Fact]
    public void NormalCard_IsNotMarkedAsToken()
    {
        var registry = MvpCurrentPack.CreateRegistry();
        var loc = new MatchRecorderLocalization(registry);
        loc.SeedIconForTest(332004, "https://example.invalid/332004.png");

        var visual = loc.ResolveCardVisual(332004);
        Assert.False(visual.IsToken);
        Assert.Equal("https://example.invalid/332004.png", visual.ImageUrl);
        Assert.Null(visual.FallbackImageUrl);
    }
}
