using GitcgEngine.Cards.Packs;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder;

/// <summary>
/// Presentation-only visual metadata for generated/token cards, keyed directly by
/// their official HoYo internal IDs from <see cref="MvpCurrentPack"/>.
/// Kept in MainApp so GitcgEngine remains completely free of UI asset URLs.
/// </summary>
public sealed record VirtualCardVisualSpec(
    int CardId,
    int ParentCardId,
    string? OfficialImageUrl = null
);

public sealed record ResolvedCardVisual(
    string? ImageUrl,
    string? FallbackImageUrl,
    bool IsToken,
    int? CardId = null
);

public static class VirtualCardVisuals
{
    public static readonly IReadOnlyDictionary<int, VirtualCardVisualSpec> ByCardId =
        new Dictionary<int, VirtualCardVisualSpec>
        {
            [MvpCurrentPack.AedonCardId] = new(MvpCurrentPack.AedonCardId, 1612),                                 // Aedon -> Illuga
            [MvpCurrentPack.MoondriftHarmonyCardId] = new(MvpCurrentPack.MoondriftHarmonyCardId, 1217),           // Moondrift Harmony -> Columbina
            [MvpCurrentPack.UnderseaTreasureCardId] = new(MvpCurrentPack.UnderseaTreasureCardId, 332031),         // Undersea Treasure -> Underwater Treasure Hunt
            [MvpCurrentPack.LumiImpressiveStrikeCardId] = new(MvpCurrentPack.LumiImpressiveStrikeCardId, 1614),   // Lumi Impressive Strike -> Linnea
            [MvpCurrentPack.LumiSuperDuperStrikeCardId] = new(MvpCurrentPack.LumiSuperDuperStrikeCardId, 1614),   // Lumi Super-duper Strike -> Linnea
            [MvpCurrentPack.FlamestriderFullThrottleCardId] = new(MvpCurrentPack.FlamestriderFullThrottleCardId, 1315),   // Flamestrider: Full Throttle -> Mavuika
            [MvpCurrentPack.FlamestriderSoaringAscentCardId] = new(MvpCurrentPack.FlamestriderSoaringAscentCardId, 1315), // Flamestrider: Soaring Ascent -> Mavuika
            [MvpCurrentPack.FlamestriderBlazingTrailCardId] = new(MvpCurrentPack.FlamestriderBlazingTrailCardId, 1315),   // Flamestrider: Blazing Trail -> Mavuika
            [MvpCurrentPack.LavaBlessingTurnfireCardId] = new(MvpCurrentPack.LavaBlessingTurnfireCardId, 331007),         // Lava Blessing: Turnfire -> Lava Blessing
            [MvpCurrentPack.LavaBlessingRemeltingCardId] = new(MvpCurrentPack.LavaBlessingRemeltingCardId, 331007),       // Lava Blessing: Remelting -> Lava Blessing
            [MvpCurrentPack.OverloadedPursuingFireCardId] = new(MvpCurrentPack.OverloadedPursuingFireCardId, 331012),     // Overloaded: Pursuing Fire -> Overload Blessing
            [MvpCurrentPack.OverloadedThunderstrikeCardId] = new(MvpCurrentPack.OverloadedThunderstrikeCardId, 331012),   // Overloaded: Thunderstrike -> Overload Blessing
            [MvpCurrentPack.Countdown2CardId] = new(MvpCurrentPack.Countdown2CardId, 332032),                     // Countdown to the Show: 2 -> Countdown: 3
            [MvpCurrentPack.Countdown1CardId] = new(MvpCurrentPack.Countdown1CardId, 332032),                     // Countdown to the Show: 1 -> Countdown: 3
            [MvpCurrentPack.SilverCapybaraCardId] = new(
                MvpCurrentPack.SilverCapybaraCardId,
                216141,
                "https://static.wikia.nocookie.net/gensin-impact/images/5/52/Silver_Capybara_Event_Card.png/revision/latest?cb=20261227153610"), // Silver Capybara -> Master Adventurer
            [MvpCurrentPack.FriendlyCompanionCardId] = new(MvpCurrentPack.FriendlyCompanionCardId, 216141),       // Friendly Companion -> Master Adventurer
            [MvpCurrentPack.FierceCompanionCardId] = new(MvpCurrentPack.FierceCompanionCardId, 216141),           // Fierce Companion -> Master Adventurer
            [MvpCurrentPack.SeatsSacredAndSecularCardId] = new(MvpCurrentPack.SeatsSacredAndSecularCardId, 1211)    // Seats Sacred and Secular -> Furina
        };
}
