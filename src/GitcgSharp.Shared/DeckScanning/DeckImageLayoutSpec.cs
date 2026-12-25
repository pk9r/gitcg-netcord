namespace GitcgSharp.Shared.DeckScanning;

public sealed record DeckSlotRect(
    int SlotIndex,
    int X,
    int Y,
    int Width,
    int Height
);

/// <summary>
/// Calibrated geometric layout specification for an in-game exported Genius Invokation TCG deck image.
/// </summary>
public sealed record DeckImageLayoutSpec(
    string Name,
    int ReferenceWidth,
    int ReferenceHeight,
    int RoleCardWidth,
    int RoleCardHeight,
    int RoleRowY,
    IReadOnlyList<int> RoleColumnXs,
    int ActionCardWidth,
    int ActionCardHeight,
    IReadOnlyList<int> ActionColumnXs,
    IReadOnlyList<int> ActionRowYs,
    double AspectRatioTolerance,
    double InnerCropRatio
)
{
    public double ReferenceAspectRatio => (double)ReferenceWidth / ReferenceHeight;

    /// <summary>
    /// Standard exported deck layout calibrated from real 1200x1630 game exports (language-agnostic).
    /// </summary>
    public static DeckImageLayoutSpec Standard1200x1630 { get; } = new(
        Name: "standard-1200x1630",
        ReferenceWidth: 1200,
        ReferenceHeight: 1630,
        RoleCardWidth: 144,
        RoleCardHeight: 240,
        RoleRowY: 176,
        RoleColumnXs: [350, 512, 674],
        ActionCardWidth: 96,
        ActionCardHeight: 160,
        ActionColumnXs: [251, 365, 479, 593, 707, 821],
        ActionRowYs: [519, 697, 875, 1053, 1231],
        AspectRatioTolerance: 0.03,
        InnerCropRatio: 0.09
    );

    public IReadOnlyList<DeckSlotRect> GetRoleSlotRects()
    {
        var rects = new DeckSlotRect[RoleColumnXs.Count];
        for (var i = 0; i < RoleColumnXs.Count; i++)
        {
            rects[i] = new DeckSlotRect(
                SlotIndex: i + 1,
                X: RoleColumnXs[i],
                Y: RoleRowY,
                Width: RoleCardWidth,
                Height: RoleCardHeight
            );
        }

        return rects;
    }

    public IReadOnlyList<DeckSlotRect> GetActionSlotRects()
    {
        var rects = new DeckSlotRect[ActionRowYs.Count * ActionColumnXs.Count];
        var index = 0;
        for (var row = 0; row < ActionRowYs.Count; row++)
        {
            for (var col = 0; col < ActionColumnXs.Count; col++)
            {
                rects[index] = new DeckSlotRect(
                    SlotIndex: index + 1,
                    X: ActionColumnXs[col],
                    Y: ActionRowYs[row],
                    Width: ActionCardWidth,
                    Height: ActionCardHeight
                );
                index++;
            }
        }

        return rects;
    }

    public bool IsAspectRatioCompatible(int width, int height, double? toleranceOverride = null)
    {
        if (width <= 0 || height <= 0)
            return false;

        var tolerance = toleranceOverride ?? AspectRatioTolerance;
        var ratio = (double)width / height;
        var relativeDelta = Math.Abs(ratio - ReferenceAspectRatio) / ReferenceAspectRatio;
        return relativeDelta <= tolerance;
    }
}
