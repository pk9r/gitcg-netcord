namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder;

/// <summary>
/// Presentation-only visual metadata for generated/token cards (`900001..900017`).
/// Kept in MainApp so GitcgEngine remains completely free of UI asset URLs.
/// Stores official HoYo internal card IDs alongside parent-card fallbacks so a
/// future static asset store/mirror can replace Wiki URLs without changing call sites.
/// </summary>
public sealed record VirtualCardVisualSpec(
    int VirtualCardId,
    int? OfficialCardId,
    int ParentCardId,
    string? OfficialImageUrl = null
);

public sealed record ResolvedCardVisual(
    string? ImageUrl,
    string? FallbackImageUrl,
    bool IsToken,
    int? OfficialCardId = null
);

public static class VirtualCardVisuals
{
    public static readonly IReadOnlyDictionary<int, VirtualCardVisualSpec> ByVirtualCardId =
        new Dictionary<int, VirtualCardVisualSpec>
        {
            [900001] = new(900001, 116121, 1612),   // Aedon -> Illuga
            [900002] = new(900002, null, 1217),     // Moondrift Harmony -> Columbina
            [900003] = new(900003, 303230, 332031), // Undersea Treasure -> Underwater Treasure Hunt
            [900004] = new(900004, 116143, 1614),   // Lumi Impressive Strike -> Linnea
            [900005] = new(900005, 116144, 1614),   // Lumi Super-duper Strike -> Linnea
            [900006] = new(900006, 113156, 1315),   // Flamestrider: Full Throttle -> Mavuika
            [900007] = new(900007, 113154, 1315),   // Flamestrider: Soaring Ascent -> Mavuika
            [900008] = new(900008, 113155, 1315),   // Flamestrider: Blazing Trail -> Mavuika
            [900009] = new(900009, 303071, 331007), // Lava Blessing: Turnfire -> Lava Blessing
            [900010] = new(900010, 303072, 331007), // Lava Blessing: Remelting -> Lava Blessing
            [900011] = new(900011, 303121, 331012), // Overloaded: Pursuing Fire -> Overload Blessing
            [900012] = new(900012, 303122, 331012), // Overloaded: Thunderstrike -> Overload Blessing
            [900013] = new(900013, 332033, 332032), // Countdown to the Show: 2 -> Countdown: 3
            [900014] = new(900014, 332034, 332032), // Countdown to the Show: 1 -> Countdown: 3
            [900015] = new(
                900015,
                116149,
                216141,
                "https://static.wikia.nocookie.net/gensin-impact/images/5/52/Silver_Capybara_Event_Card.png/revision/latest?cb=20261227153610"), // Silver Capybara -> Master Adventurer
            [900016] = new(900016, 116146, 216141), // Friendly Companion -> Master Adventurer
            [900017] = new(900017, 116147, 216141)  // Fierce Companion -> Master Adventurer
        };
}
