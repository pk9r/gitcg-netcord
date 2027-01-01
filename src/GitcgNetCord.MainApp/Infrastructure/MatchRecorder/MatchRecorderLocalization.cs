using GitcgEngine.Cards;
using GitcgEngine.Events;
using GitcgEngine.Serialization;
using GitcgNetCord.Core.Infrastructure.HoyolabServices;

namespace GitcgNetCord.MainApp.Infrastructure.MatchRecorder;

public sealed class MatchRecorderLocalization(
    CardDefinitionRegistry registry,
    HoyolabCardRoleService? roleService = null,
    HoyolabCardActionService? actionService = null
)
{
    private readonly Dictionary<string, string> _cachedNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, string> _cachedIcons = [];

    public string CurrentLang { get; private set; } = "en-us";

    public bool IsVietnamese => string.Equals(CurrentLang, "vi-vn", StringComparison.OrdinalIgnoreCase);

    public void SetLanguage(string lang)
    {
        CurrentLang = string.Equals(lang, "vi-vn", StringComparison.OrdinalIgnoreCase)
            ? "vi-vn"
            : "en-us";
    }

    public string Text(string en, string vi) => IsVietnamese ? vi : en;

    public async Task WarmCardNamesAsync(string? lang = null)
    {
        var target = lang ?? CurrentLang;
        if (roleService is null || actionService is null)
        {
            return;
        }

        try
        {
            var roles = await roleService.GetCardRolesAsync(target);
            foreach (var role in roles.Roles)
            {
                _cachedNames[$"{target}:{role.Basic.ItemId}"] = role.Basic.Name;
                CacheIcon(role.Basic.ItemId, role.Basic.Icon, role.Basic.IconSmall);
            }

            var actions = await actionService.GetCardActionsAsync(target);
            foreach (var action in actions.Actions)
            {
                _cachedNames[$"{target}:{action.Basic.ItemId}"] = action.Basic.Name;
                CacheIcon(action.Basic.ItemId, action.Basic.Icon, action.Basic.IconSmall);
            }
        }
        catch
        {
            // Fall back cleanly to embedded registry English names when HoYoLAB is offline.
        }
    }

    public string GetCardName(int cardId, string? lang = null)
    {
        var target = lang ?? CurrentLang;
        if (_cachedNames.TryGetValue($"{target}:{cardId}", out var localized))
        {
            return localized;
        }

        return registry.GetRoleDefinition(cardId)?.Name
            ?? registry.GetActionDefinition(cardId)?.Name
            ?? $"#{cardId}";
    }

    public string? GetCardImageUrl(int cardId)
    {
        var visual = ResolveCardVisual(cardId);
        return visual.ImageUrl ?? visual.FallbackImageUrl;
    }

    public ResolvedCardVisual ResolveCardVisual(int cardId)
    {
        if (VirtualCardVisuals.ByVirtualCardId.TryGetValue(cardId, out var tokenSpec))
        {
            var officialUrl = tokenSpec.OfficialCardId is { } oid && _cachedIcons.TryGetValue(oid, out var cachedOfficial)
                ? cachedOfficial
                : tokenSpec.OfficialImageUrl;
            var fallbackUrl = _cachedIcons.TryGetValue(tokenSpec.ParentCardId, out var parentUrl)
                ? parentUrl
                : null;
            return new ResolvedCardVisual(
                officialUrl ?? fallbackUrl,
                fallbackUrl,
                IsToken: true,
                tokenSpec.OfficialCardId
            );
        }

        return new ResolvedCardVisual(
            _cachedIcons.TryGetValue(cardId, out var url) ? url : null,
            null,
            IsToken: false
        );
    }

    internal void SeedIconForTest(int cardId, string url) => _cachedIcons[cardId] = url;

    public string? GetActionCostText(int cardId)
    {
        var def = registry.GetActionDefinition(cardId);
        return def is null ? null : FormatDiceCost(def.Cost, def.EnergyCost);
    }

    public string FormatDiceCost(GitcgEngine.Engine.DiceCost cost, int energyCost = 0)
    {
        var parts = new List<string>();
        if (cost.MatchingElement > 0)
        {
            parts.Add($"{cost.MatchingElement} {cost.FixedElement}");
        }

        if (cost.SameElement > 0)
        {
            parts.Add($"{cost.SameElement} {Text("Same", "Cùng hệ")}");
        }

        if (cost.Unaligned > 0)
        {
            parts.Add($"{cost.Unaligned} {Text("Any", "Bất kỳ")}");
        }

        if (energyCost > 0)
        {
            parts.Add($"{energyCost} EN");
        }

        return parts.Count == 0 ? "0" : string.Join(" + ", parts);
    }

    public IReadOnlyList<GitcgEngine.Cards.SkillDefinition> GetCharacterSkills(int roleCardId) =>
        registry.GetRoleDefinition(roleCardId)?.Skills ?? [];

    public string FormatChoiceOption(string? promptKey, int optionId) => (promptKey, optionId) switch
    {
        ("mavuika_flamestrider", 1) => Text("Flamestrider: Full Throttle", "Flamestrider: Toàn tốc"),
        ("mavuika_flamestrider", 2) => Text("Flamestrider: Soaring Ascent", "Flamestrider: Bay cao"),
        ("mavuika_flamestrider", 3) => Text("Flamestrider: Blazing Trail", "Flamestrider: Vệt lửa"),
        ("lost_legacies_choice", 1) => Text("Disperse the Calamity (opp highest -> bottom)", "Xua tan tai ương (lá cao nhất đối thủ -> đáy)"),
        ("lost_legacies_choice", 2) => Text("Sanctify the Defiled (hand -> bottom, draw +1)", "Thanh tẩy (tay -> đáy, rút +1)"),
        ("lava_blessing_choice", 1) => Text("Lava Blessing: Turnfire", "Chúc phúc Nham: Chuyển hỏa"),
        ("lava_blessing_choice", 2) => Text("Lava Blessing: Remelting", "Chúc phúc Nham: Tái nung"),
        ("overload_blessing_choice", 1) => Text("Overloaded: Pursuing Fire", "Quá tải: Hỏa truy kích"),
        ("overload_blessing_choice", 2) => Text("Overloaded: Thunderstrike", "Quá tải: Sấm đánh"),
        ("varka_windbound_choice", 1) => Text("Four Winds' Ascension (6 Anemo DMG)", "Tứ Phong Thăng Hoa (6 Phong)"),
        ("varka_windbound_choice", 2) => Text("Elemental Infusion + 2 Normal Attacks", "Đính kèm nguyên tố + 2 Đánh thường"),
        _ => $"#{optionId}"
    };

    public bool IsActionFast(int cardId) =>
        registry.GetActionDefinition(cardId)?.IsFastAction ?? true;

    private void CacheIcon(int itemId, string? icon, string? iconSmall)
    {
        var url = !string.IsNullOrWhiteSpace(icon) ? icon : iconSmall;
        if (!string.IsNullOrWhiteSpace(url))
        {
            _cachedIcons[itemId] = url;
        }
    }

    public string FormatEvent(MatchEvent ev, string? lang = null) =>
        MatchEventFormatter.Format(ev, new DelegatingResolver(this), lang ?? CurrentLang);

    public IReadOnlyList<DeckCardOption> GetAvailableDeckOptions(
        GitcgEngine.Model.PlayerState player,
        IReadOnlyList<int> deckActionCardIds
    )
    {
        if (deckActionCardIds.Count == 0)
        {
            return [];
        }

        var counts = new Dictionary<int, int>();
        foreach (var id in deckActionCardIds)
        {
            counts[id] = counts.GetValueOrDefault(id) + 1;
        }

        foreach (var known in player.Hand.Concat(player.DiscardPile))
        {
            if (known.CardId.TryGetValue(out var knownId) && counts.TryGetValue(knownId, out var remaining))
            {
                if (remaining <= 1) counts.Remove(knownId);
                else counts[knownId] = remaining - 1;
            }
        }

        return counts
            .Select(kv => new DeckCardOption(kv.Key, GetCardName(kv.Key), kv.Value))
            .OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private sealed class DelegatingResolver(MatchRecorderLocalization owner) : ICardNameResolver
    {
        public string ResolveCardName(int cardId, string lang) => owner.GetCardName(cardId, lang);
    }
}

public sealed record DeckCardOption(int CardId, string Name, int Remaining);
