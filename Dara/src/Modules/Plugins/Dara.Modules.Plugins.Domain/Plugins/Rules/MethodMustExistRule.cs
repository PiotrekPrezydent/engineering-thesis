using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Domain.Plugins.Rules;

// a method of the release the documentation is for
public class MethodMustExistRule : IBusinessRule
{
    private readonly PluginRelease _release;
    private readonly string _methodKey;

    public MethodMustExistRule(PluginRelease release, string methodKey)
    {
        _release = release;
        _methodKey = methodKey;
    }

    public string Message => $"Release has no method {_methodKey}";

    public bool IsBroken()
    {
        return _release.FindMethod(_methodKey) is null;
    }
}
