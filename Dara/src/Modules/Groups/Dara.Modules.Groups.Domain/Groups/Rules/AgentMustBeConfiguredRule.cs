using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

// without an agent nobody answers a prompt, so it is not even saved
public class AgentMustBeConfiguredRule : IBusinessRule
{
    private readonly AgentConfigurationId? _configurationId;

    public AgentMustBeConfiguredRule(AgentConfigurationId? configurationId)
    {
        _configurationId = configurationId;
    }

    public string Message => "The group has no agent, its owner must choose one";

    public bool IsBroken()
    {
        return _configurationId is null;
    }
}
