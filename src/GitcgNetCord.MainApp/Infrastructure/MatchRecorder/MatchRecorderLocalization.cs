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
            }

            var actions = await actionService.GetCardActionsAsync(target);
            foreach (var action in actions.Actions)
            {
                _cachedNames[$"{target}:{action.Basic.ItemId}"] = action.Basic.Name;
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

    public string FormatEvent(MatchEvent ev, string? lang = null) =>
        MatchEventFormatter.Format(ev, new DelegatingResolver(this), lang ?? CurrentLang);

    private sealed class DelegatingResolver(MatchRecorderLocalization owner) : ICardNameResolver
    {
        public string ResolveCardName(int cardId, string lang) => owner.GetCardName(cardId, lang);
    }
}
