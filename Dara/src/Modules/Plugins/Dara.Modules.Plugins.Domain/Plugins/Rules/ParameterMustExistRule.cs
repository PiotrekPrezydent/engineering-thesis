using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Domain.Plugins.Rules;

// a parameter of the method in the release the documentation is for
public class ParameterMustExistRule : IBusinessRule
{
    private readonly PluginRelease _release;
    private readonly string _methodKey;
    private readonly string _parameterName;

    public ParameterMustExistRule(PluginRelease release, string methodKey, string parameterName)
    {
        _release = release;
        _methodKey = methodKey;
        _parameterName = parameterName;
    }

    public string Message => $"Method {_methodKey} has no parameter {_parameterName}";

    public bool IsBroken()
    {
        return _release.FindMethod(_methodKey)?.FindParameter(_parameterName) is null;
    }
}
