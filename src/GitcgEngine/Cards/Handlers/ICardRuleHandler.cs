using GitcgEngine.Engine;

namespace GitcgEngine.Cards.Handlers;

public interface IRoleRuleHandler
{
    void ResolveSkill(RuleExecutionContext context, int skillIndex);
}

public interface IActionCardRuleHandler
{
    void Resolve(RuleExecutionContext context);
}

public sealed class DelegateRoleRuleHandler(Action<RuleExecutionContext, int> resolver) : IRoleRuleHandler
{
    public void ResolveSkill(RuleExecutionContext context, int skillIndex) => resolver(context, skillIndex);
}

public sealed class DelegateActionCardRuleHandler(Action<RuleExecutionContext> resolver) : IActionCardRuleHandler
{
    public void Resolve(RuleExecutionContext context) => resolver(context);
}
