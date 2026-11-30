using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

// a bound parameter would lose its value, so bindings are removed first
public class VariableMustNotBeBoundRule : IBuisnessRule
{
    private readonly IReadOnlyList<FunctionDocumentation> _documentation;
    private readonly PluginVariableId _variableId;

    public VariableMustNotBeBoundRule(IReadOnlyList<FunctionDocumentation> documentation, PluginVariableId variableId)
    {
        _documentation = documentation;
        _variableId = variableId;
    }

    public string Message => "Variable is bound to a parameter";

    public bool IsBroken()
    {
        return _documentation.SelectMany(d => d.Parameters).Any(p => p.Binding?.VariableId == _variableId);
    }
}
