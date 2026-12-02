using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Rules;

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
