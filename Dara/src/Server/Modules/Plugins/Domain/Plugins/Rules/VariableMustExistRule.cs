using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

public class VariableMustExistRule : IBuisnessRule
{
    private readonly IReadOnlyList<PluginVariable> _variables;
    private readonly PluginVariableId _variableId;

    public VariableMustExistRule(IReadOnlyList<PluginVariable> variables, PluginVariableId variableId)
    {
        _variables = variables;
        _variableId = variableId;
    }

    public string Message => "Plugin has no such variable";

    public bool IsBroken()
    {
        return _variables.All(v => v.Id != _variableId);
    }
}
