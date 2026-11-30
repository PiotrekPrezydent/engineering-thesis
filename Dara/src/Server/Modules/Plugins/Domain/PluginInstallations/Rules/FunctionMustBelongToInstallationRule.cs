using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations.Rules;

// a function of the confirmed release
public class FunctionMustBelongToInstallationRule : IBuisnessRule
{
    private readonly IReadOnlyList<InstalledFunction> _functions;
    private readonly string _functionName;

    public FunctionMustBelongToInstallationRule(IReadOnlyList<InstalledFunction> functions, string functionName)
    {
        _functions = functions;
        _functionName = functionName;
    }

    public string Message => "Installed release has no function with this name";

    public bool IsBroken()
    {
        return _functions.All(f => f.FunctionName != _functionName);
    }
}
