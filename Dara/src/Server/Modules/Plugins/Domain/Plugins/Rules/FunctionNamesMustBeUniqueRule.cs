using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

// overloads share a name; names differing only in letter case would collide in tool aliases
public class FunctionNamesMustBeUniqueRule : IBuisnessRule
{
    private readonly IReadOnlyList<FunctionSignature> _functions;

    public FunctionNamesMustBeUniqueRule(IReadOnlyList<FunctionSignature> functions)
    {
        _functions = functions;
    }

    public string Message => "Function names must be unique within a plugin";

    public bool IsBroken()
    {
        return _functions
            .GroupBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
            .Any(g => g.Count() > 1);
    }
}
