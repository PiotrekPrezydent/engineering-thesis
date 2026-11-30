using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations.Rules;

// a late failure of an older target changes nothing
public class FailureMustConcernTargetRule : IBuisnessRule
{
    private readonly PluginReleaseId _targetReleaseId;
    private readonly PluginReleaseId _releaseId;

    public FailureMustConcernTargetRule(PluginReleaseId targetReleaseId, PluginReleaseId releaseId)
    {
        _targetReleaseId = targetReleaseId;
        _releaseId = releaseId;
    }

    public string Message => "Reported failure is not about the target of the installation";

    public bool IsBroken()
    {
        return _releaseId != _targetReleaseId;
    }
}
