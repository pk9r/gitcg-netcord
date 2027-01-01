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
    private readonly Dictionary<(string Version, int CardId), ActionCardDefinition> _virtualActions = new();
    private readonly Dictionary<(string Version, int CardId), IRoleRuleHandler> _roleHandlers = new();
    private readonly Dictionary<(string Version, int CardId), IActionCardRuleHandler> _actionHandlers = new();
    private readonly Dictionary<string, Action<RuleExecutionContext, PlayerId, SummonInstance>> _summonEndPhaseHandlers = new(StringComparer.Ordinal);
    private readonly Dictionary<int, Action<RuleExecutionContext, int>> _techniqueHandlers = [];
    private readonly Dictionary<string, Action<RuleExecutionContext, PendingChoice, IReadOnlyList<int>>> _choiceResolvers = new(StringComparer.Ordinal);
    private readonly List<Action<TriggerBus>> _triggerRegistrars = [];
    private readonly List<Action<RuleExecutionContext>> _matchStartedHandlers = [];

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

    public CardDefinitionRegistry RegisterVirtualAction(ActionCardDefinition definition, IActionCardRuleHandler handler)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(handler);
        _virtualActions[(definition.GameVersion, definition.CardId)] = definition;
        _actionHandlers[(definition.GameVersion, definition.CardId)] = handler;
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

    public CardDefinitionRegistry RegisterSummonEndPhase(
        string summonKey,
        Action<RuleExecutionContext, PlayerId, SummonInstance> handler
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(summonKey);
        ArgumentNullException.ThrowIfNull(handler);
        _summonEndPhaseHandlers[summonKey] = handler;
        return this;
    }

    public CardDefinitionRegistry RegisterTechniqueHandler(
        int techniqueCardId,
        Action<RuleExecutionContext, int> handler
    )
    {
        ArgumentNullException.ThrowIfNull(handler);
        _techniqueHandlers[techniqueCardId] = handler;
        return this;
    }

    public CardDefinitionRegistry RegisterMatchStartedHandler(Action<RuleExecutionContext> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _matchStartedHandlers.Add(handler);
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

    public ActionCardDefinition? GetActionDefinition(int cardId, string? gameVersion = null)
    {
        var key = (gameVersion ?? ActiveGameVersion, cardId);
        return _actions.GetValueOrDefault(key) ?? _virtualActions.GetValueOrDefault(key);
    }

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
        var isTeamFood = action.CardType == ActionCardType.Food && action.Tags.Contains("team_food", StringComparer.OrdinalIgnoreCase);
        return new ActionCardExecutionSpec(
            action.CardType,
            action.Cost,
            action.IsFastAction,
            action.DiscardOnPlay,
            handler is null ? null : handler.Resolve,
            isTeamFood
        );
    }

    public IReadOnlyList<SkillExecutionSpec> GetCharacterSkills(int characterCardId)
    {
        var role = GetRoleDefinition(characterCardId);
        if (role is null) return [];
        _roleHandlers.TryGetValue((ActiveGameVersion, characterCardId), out var handler);
        return role.Skills
            .OrderBy(s => s.Index)
            .Select(skill => new SkillExecutionSpec(
                skill.Type,
                skill.Cost,
                skill.EnergyCost,
                skill.EnergyGain,
                handler is null ? null : ctx => handler.ResolveSkill(ctx, skill.Index)
            ))
            .ToArray();
    }

    public IReadOnlyList<string> GetCharacterTags(int characterCardId) =>
        GetRoleDefinition(characterCardId)?.Tags ?? [];

    public bool IsTalentCard(int cardId) =>
        GetActionDefinition(cardId) is { } def &&
        (def.CardType == ActionCardType.Talent || def.Tags.Contains("talent", StringComparer.OrdinalIgnoreCase));

    public bool IsCardType(int cardId, ActionCardType type) =>
        GetActionDefinition(cardId)?.CardType == type;

    public void ExecuteSummonEndPhase(RuleExecutionContext context, PlayerId owner, SummonInstance summon)
    {
        if (_summonEndPhaseHandlers.TryGetValue(summon.SummonKey, out var handler))
        {
            handler(context, owner, summon);
        }
    }

    public void ResolveTechnique(RuleExecutionContext context, int characterSlotIndex, int techniqueCardId)
    {
        if (_techniqueHandlers.TryGetValue(techniqueCardId, out var handler))
        {
            handler(context, characterSlotIndex);
        }
    }

    public void OnMatchStarted(RuleExecutionContext context)
    {
        foreach (var handler in _matchStartedHandlers)
        {
            handler(context);
        }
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
