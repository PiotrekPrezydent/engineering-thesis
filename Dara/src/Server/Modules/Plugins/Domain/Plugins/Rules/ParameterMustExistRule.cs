using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

// a parameter of the function in any release
public class ParameterMustExistRule : IBuisnessRule
{
    private readonly IReadOnlyList<PluginRelease> _releases;
    private readonly string _functionName;
    private readonly string _parameterName;

    public ParameterMustExistRule(IReadOnlyList<PluginRelease> releases, string functionName, string parameterName)
    {
        _releases = releases;
        _functionName = functionName;
        _parameterName = parameterName;
    }

    public string Message => "Function has no parameter with this name";

    public bool IsBroken()
    {
        return _releases.All(r => r.FindFunction(_functionName)?.FindParameter(_parameterName) is null);
    }
}
