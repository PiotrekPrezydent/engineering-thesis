using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

// a variable is one value a person types in the panel, lists and objects are left out
public class VariableTypeMustBeSimpleRule : IBuisnessRule
{
    private readonly TypeDescription _type;

    public VariableTypeMustBeSimpleRule(TypeDescription type)
    {
        _type = type;
    }

    public string Message => "Variable type must be a string, integer, number or boolean";

    public bool IsBroken()
    {
        return _type is not (StringType or IntegerType or NumberType or BooleanType);
    }
}
