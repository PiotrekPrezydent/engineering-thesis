using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins.Rules;

// a function of any release, installations with older releases still use its documentation
public class FunctionMustExistRule : IBuisnessRule
{
    private readonly IReadOnlyList<PluginRelease> _releases;
    private readonly string _functionName;

    public FunctionMustExistRule(IReadOnlyList<PluginRelease> releases, string functionName)
    {
        _releases = releases;
        _functionName = functionName;
    }

    public string Message => "Plugin has no function with this name";

    public bool IsBroken()
    {
        return _releases.All(r => r.FindFunction(_functionName) is null);
    }
}
