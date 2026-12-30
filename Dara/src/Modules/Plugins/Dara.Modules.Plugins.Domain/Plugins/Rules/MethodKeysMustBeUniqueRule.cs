using Dara.Modules.Plugins.Domain.Plugins.Signatures;

namespace Dara.Modules.Plugins.Domain.Plugins.Rules;

// overloads share a key, also classes of the same name; keys differing only in letter case would collide in tool aliases
public class MethodKeysMustBeUniqueRule : IBusinessRule
{
    private readonly IReadOnlyList<MethodSignature> _methods;

    public MethodKeysMustBeUniqueRule(IReadOnlyList<MethodSignature> methods)
    {
        _methods = methods;
    }

    public string Message => "Method keys must be unique within a plugin";

    public bool IsBroken()
    {
        return _methods
            .GroupBy(m => m.Key, StringComparer.OrdinalIgnoreCase)
            .Any(g => g.Count() > 1);
    }
}
