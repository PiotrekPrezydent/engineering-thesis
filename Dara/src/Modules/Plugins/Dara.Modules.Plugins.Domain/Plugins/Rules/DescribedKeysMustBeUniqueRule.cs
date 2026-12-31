using Dara.Modules.Plugins.Domain.Plugins.Documentation;

namespace Dara.Modules.Plugins.Domain.Plugins.Rules;

// only the first of two descriptions would be read, also the first of two limits of a parameter
public class DescribedKeysMustBeUniqueRule : IBusinessRule
{
    private readonly IReadOnlyList<MethodDocumentation> _methods;

    public DescribedKeysMustBeUniqueRule(IReadOnlyList<MethodDocumentation> methods)
    {
        _methods = methods;
    }

    public string Message => "A method or a parameter is described more than once";

    public bool IsBroken()
    {
        return HasDuplicates(_methods.Select(m => m.MethodKey)) || _methods.Any(m => HasDuplicates(m.Parameters.Select(p => p.ParameterName)));
    }

    private static bool HasDuplicates(IEnumerable<string> keys)
    {
        return keys.GroupBy(k => k).Any(g => g.Count() > 1);
    }
}
