using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations.Rules;

// a late confirmation of an older target changes nothing
public class ConfirmedReleaseMustBeTargetRule : IBuisnessRule
{
    private readonly PluginReleaseId _targetReleaseId;
    private readonly PluginReleaseId _confirmedReleaseId;

    public ConfirmedReleaseMustBeTargetRule(PluginReleaseId targetReleaseId, PluginReleaseId confirmedReleaseId)
    {
        _targetReleaseId = targetReleaseId;
        _confirmedReleaseId = confirmedReleaseId;
    }

    public string Message => "Confirmed release is not the target of the installation";

    public bool IsBroken()
    {
        return _confirmedReleaseId != _targetReleaseId;
    }
}
