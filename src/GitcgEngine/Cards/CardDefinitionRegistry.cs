using GitcgEngine.Cards.Handlers;
using GitcgEngine.Engine;
using GitcgEngine.Model;

namespace GitcgEngine.Cards;

/// <summary>
/// Versioned hybrid card registry pairing JSON metadata definitions with C# Fluent rule handlers.
/// Implements <see cref="IMatchRuleProvider"/> so it plugs straight into <see cref="MatchEngine"/>.
/// </summary>
public sealed class CardDefinitionRegistry(string activeGameVersion = "current") : IMatchRuleProvider
{
    private readonly Dictionary<(string Version, int CardId), RoleCardDefinition> _roles = new();
    private readonly Dictionary<(string Version, int CardId), ActionCardDefinition> _actions = new();
    private readonly Dictionary<(string Version, int CardId), IRoleRuleHandler> _roleHandlers = new();
    private readonly Dictionary<(string Version, int CardId), IActionCardRuleHandler> _actionHandlers = new();
    private readonly Dictionary<string, Action<RuleExecutionContext, PendingChoice, IReadOnlyList<int>>> _choiceResolvers = new(StringComparer.Ordinal);
    private readonly List<Action<TriggerBus>> _triggerRegistrars = [];

    public string ActiveGameVersion { get; } = activeGameVersion;

    public IReadOnlyCollection<RoleCardDefinition> Roles =>
        _roles.Where(kv => string.Equals(kv.Key.Version, ActiveGameVersion, StringComparison.OrdinalIgnoreCase))
            .Select(kv => kv.Value)
            .ToArray();

    public IReadOnlyCollection<ActionCardDefinition> Actions =>
        _actions.Where(kv => string.Equals(kv.Key.Version, ActiveGameVersion, StringComparison.OrdinalIgnoreCase))
            .Select(kv => kv.Value)
            .ToArray();

    public CardDefinitionRegistry LoadEmbeddedMetadata(string gameVersion)
    {
        var rolePack = CardMetadataLoader.LoadEmbeddedRoles(gameVersion);
        foreach (var role in rolePack.Roles)
        {
            RegisterRole(role);
        }

        var actionPack = CardMetadataLoader.LoadEmbeddedActions(gameVersion);
        foreach (var action in actionPack.Actions)
        {
            RegisterAction(action);
        }

        return this;
    }

    public CardDefinitionRegistry RegisterRole(RoleCardDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        _roles[(definition.GameVersion, definition.CardId)] = definition;
        return this;
    }

    public CardDefinitionRegistry RegisterAction(ActionCardDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        _actions[(definition.GameVersion, definition.CardId)] = definition;
        return this;
    }

    public CardDefinitionRegistry RegisterRoleHandler(string gameVersion, int cardId, IRoleRuleHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _roleHandlers[(gameVersion, cardId)] = handler;
        return this;
    }

    public CardDefinitionRegistry RegisterActionHandler(string gameVersion, int cardId, IActionCardRuleHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _actionHandlers[(gameVersion, cardId)] = handler;
        return this;
    }

    public CardDefinitionRegistry RegisterTrigger(Action<TriggerBus> registrar)
    {
        ArgumentNullException.ThrowIfNull(registrar);
        _triggerRegistrars.Add(registrar);
        return this;
    }

    public CardDefinitionRegistry RegisterChoiceResolver(
        string promptKey,
        Action<RuleExecutionContext, PendingChoice, IReadOnlyList<int>> resolver
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(promptKey);
        ArgumentNullException.ThrowIfNull(resolver);
        _choiceResolvers[promptKey] = resolver;
        return this;
    }

    public RoleCardDefinition? GetRoleDefinition(int cardId, string? gameVersion = null) =>
        _roles.GetValueOrDefault((gameVersion ?? ActiveGameVersion, cardId));

    public ActionCardDefinition? GetActionDefinition(int cardId, string? gameVersion = null) =>
        _actions.GetValueOrDefault((gameVersion ?? ActiveGameVersion, cardId));

    public IReadOnlyList<int> GetUnverifiedCardIds(string? gameVersion = null)
    {
        var version = gameVersion ?? ActiveGameVersion;
        var roleIds = _roles.Values.Where(r => r.GameVersion == version && !r.IsEffectVerified).Select(r => r.CardId);
        var actionIds = _actions.Values.Where(a => a.GameVersion == version && !a.IsEffectVerified).Select(a => a.CardId);
        return roleIds.Concat(actionIds).OrderBy(id => id).ToArray();
    }

    public ElementType? GetCharacterElement(int characterCardId) =>
        GetRoleDefinition(characterCardId)?.Element;

    public int? GetCharacterMaxHp(int characterCardId) =>
        GetRoleDefinition(characterCardId)?.MaxHp;

    public int? GetCharacterMaxEnergy(int characterCardId) =>
        GetRoleDefinition(characterCardId)?.MaxEnergy;

    public SkillExecutionSpec? GetSkill(int characterCardId, int skillIndex)
    {
        var role = GetRoleDefinition(characterCardId);
        var skill = role?.Skills.FirstOrDefault(s => s.Index == skillIndex);
        if (role is null || skill is null)
        {
            return null;
        }

        _roleHandlers.TryGetValue((ActiveGameVersion, characterCardId), out var handler);
        return new SkillExecutionSpec(
            skill.Type,
            skill.Cost,
            skill.EnergyCost,
            skill.EnergyGain,
            handler is null ? null : ctx => handler.ResolveSkill(ctx, skillIndex)
        );
    }

    public ActionCardExecutionSpec? GetActionCard(int cardId)
    {
        var action = GetActionDefinition(cardId);
        if (action is null)
        {
            return null;
        }

        _actionHandlers.TryGetValue((ActiveGameVersion, cardId), out var handler);
        return new ActionCardExecutionSpec(
            action.CardType,
            action.Cost,
            action.IsFastAction,
            action.DiscardOnPlay,
            handler is null ? null : handler.Resolve
        );
    }

    public void RegisterTriggers(TriggerBus triggerBus)
    {
        ArgumentNullException.ThrowIfNull(triggerBus);
        foreach (var registrar in _triggerRegistrars)
        {
            registrar(triggerBus);
        }
    }

    public void ResolveChoice(RuleExecutionContext context, PendingChoice choice, IReadOnlyList<int> selectedOptionIds)
    {
        if (choice.PromptKey is not null && _choiceResolvers.TryGetValue(choice.PromptKey, out var resolver))
        {
            resolver(context, choice, selectedOptionIds);
        }
    }
}
