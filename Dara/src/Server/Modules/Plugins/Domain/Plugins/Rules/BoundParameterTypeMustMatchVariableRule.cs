using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

// every value of the variable fits the parameter, so an installation checks values only against the variable type
public class BoundParameterTypeMustMatchVariableRule : IBuisnessRule
{
    private readonly TypeDescription _parameterType;
    private readonly TypeDescription _variableType;

    public BoundParameterTypeMustMatchVariableRule(TypeDescription parameterType, TypeDescription variableType)
    {
        _parameterType = parameterType;
        _variableType = variableType;
    }

    public string Message => "Parameter type does not accept every value of the variable";

    public bool IsBroken()
    {
        return !_parameterType.Accepts(_variableType);
    }
}
