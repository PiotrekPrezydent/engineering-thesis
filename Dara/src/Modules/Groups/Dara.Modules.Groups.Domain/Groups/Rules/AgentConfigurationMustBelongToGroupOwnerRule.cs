using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Domain.Groups.Rules;

// the account of the group owner pays for the model, so a group uses only its configurations
public class AgentConfigurationMustBelongToGroupOwnerRule : IBusinessRule
{
    private readonly AgentOwner? _groupOwner;
    private readonly AgentConfigurationId? _configurationId;

    public AgentConfigurationMustBelongToGroupOwnerRule(AgentOwner? groupOwner, AgentConfigurationId? configurationId)
    {
        _groupOwner = groupOwner;
        _configurationId = configurationId;
    }

    public string Message => "The agent configuration does not belong to the group owner";

    public bool IsBroken()
    {
        return _configurationId is not null && _groupOwner?.FindConfiguration(_configurationId) is null;
    }
}
