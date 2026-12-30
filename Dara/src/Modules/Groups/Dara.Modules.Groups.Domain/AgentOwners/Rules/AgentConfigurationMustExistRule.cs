namespace Dara.Modules.Groups.Domain.AgentOwners.Rules;

// a configuration of another account looks like one that does not exist
public class AgentConfigurationMustExistRule : IBusinessRule
{
    private readonly AgentConfiguration? _configuration;

    public AgentConfigurationMustExistRule(AgentConfiguration? configuration)
    {
        _configuration = configuration;
    }

    public string Message => "The account has no such agent configuration";

    public bool IsBroken()
    {
        return _configuration is null;
    }
}
