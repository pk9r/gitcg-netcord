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

    public string? GetCardImageUrl(int cardId) =>
        _cachedIcons.TryGetValue(cardId, out var url) ? url : null;

    public string? GetActionCostText(int cardId)
    {
        var def = registry.GetActionDefinition(cardId);
        if (def is null)
        {
            return null;
        }

        var parts = new List<string>();
        var cost = def.Cost;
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

        if (def.EnergyCost > 0)
        {
            parts.Add($"{def.EnergyCost} EN");
        }

        return parts.Count == 0 ? "0" : string.Join(" + ", parts);
    }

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
