namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder;

public sealed record MatchDeckPreset(
    string Id,
    string LabelEn,
    string LabelVi,
    string SharingCode,
    IReadOnlyList<int> RoleCardIds
);

public sealed record RecentDeckEntry(
    string SharingCode,
    string Label,
    IReadOnlyList<int> RoleCardIds,
    IReadOnlyList<int> ActionCardIds,
    DateTimeOffset LastUsedUtc
);

public sealed record MatchSetupPrefs(
    string? LastP1SharingCode = null,
    string? LastP2SharingCode = null,
    IReadOnlyList<RecentDeckEntry>? RecentDecks = null
)
{
    public IReadOnlyList<RecentDeckEntry> EffectiveRecentDecks => RecentDecks ?? [];

    public const int MaxRecentDecks = 10;

    public MatchSetupPrefs WithUsedDeck(
        bool isPlayer1,
        string sharingCode,
        string label,
        IReadOnlyList<int> roleCardIds,
        IReadOnlyList<int> actionCardIds,
        DateTimeOffset nowUtc
    )
    {
        var trimmed = sharingCode.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return this;
        }

        var updated = new List<RecentDeckEntry>(EffectiveRecentDecks.Count + 1)
        {
            new(trimmed, label, roleCardIds.ToArray(), actionCardIds.ToArray(), nowUtc)
        };

        foreach (var existing in EffectiveRecentDecks)
        {
            if (updated.Count >= MaxRecentDecks)
            {
                break;
            }

            if (!string.Equals(existing.SharingCode, trimmed, StringComparison.Ordinal))
            {
                updated.Add(existing);
            }
        }

        return this with
        {
            LastP1SharingCode = isPlayer1 ? trimmed : LastP1SharingCode,
            LastP2SharingCode = isPlayer1 ? LastP2SharingCode : trimmed,
            RecentDecks = updated
        };
    }
}

public static class MatchDeckPresets
{
    public static readonly IReadOnlyList<MatchDeckPreset> All =
    [
        new(
            "linnea-furina-illuga",
            "Linnea / Furina / Illuga",
            "Linnea / Furina / Illuga",
            "JzHhCGwQJoHSO38YJ6HwiqQgCkJBBFcgFWJxBrkgIXLSB0UjJIJQR/QkD3JBXgMdEMAA",
            [1614, 1211, 1612]
        ),
        new(
            "linnea-mavuika-illuga",
            "Linnea / Mavuika / Illuga",
            "Linnea / Mavuika / Illuga",
            "J1LhRd4PJkDR9OEWHoESin8YJ6LwA5cgDDIQBMEgDEKgBsogDWKQatkmIaLSgkQoJCAA",
            [1614, 1315, 1612]
        ),
        new(
            "lyney-yae-goldflame",
            "Lyney / Yae Miko / Goldflame",
            "Lyney / Yae Miko / Goldflame",
            "ESCQ9CEPIkDR9pMPGWExlasZGlGx+Z0fGZLSOFIjJ4JAR+MkDnEwPvETD+IQX/IlD/AA",
            [1310, 1408, 2306]
        ),
        new(
            "razor-chongyun-azhdaha",
            "Razor / Chongyun / Azhdaha",
            "Razor / Chongyun / Azhdaha",
            "ATGwAwQQEYFiO28TErGhiioYCaFwlaQgE3IxB1cjGYIxR5MkC3LiXh0mD6JAavQdEMAA",
            [1402, 1104, 2602]
        ),
        new(
            "sethos-varka-columbina",
            "Sethos / Varka / Columbina",
            "Sethos / Varka / Columbina",
            "HrNTfncQJ0HD9XkRKDKBBJgRCoJxCaUUC7JCPDIaFFISljQhFGIyDJQRGrIzDXwRKMEB",
            [1413, 1517, 1217]
        )
    ];
}
