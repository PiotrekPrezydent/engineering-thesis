using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations.Rules;

// the client must have confirmed some release, installed or updating
public class PluginMustBeInstalledToEnableRule : IBuisnessRule
{
    private readonly PluginReleaseId? _installedReleaseId;

    public PluginMustBeInstalledToEnableRule(PluginReleaseId? installedReleaseId)
    {
        _installedReleaseId = installedReleaseId;
    }

    public string Message => "Plugin must be installed on the client before it is enabled";

    public bool IsBroken()
    {
        return _installedReleaseId is null;
    }
}
