using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Domain.PluginInstallations.Rules;

public class ReleaseMustDifferFromTargetRule : IBuisnessRule
{
    private readonly PluginReleaseId _targetReleaseId;
    private readonly PluginReleaseId _releaseId;

    public ReleaseMustDifferFromTargetRule(PluginReleaseId targetReleaseId, PluginReleaseId releaseId)
    {
        _targetReleaseId = targetReleaseId;
        _releaseId = releaseId;
    }

    public string Message => "Installation already targets this release";

    public bool IsBroken()
    {
        return _releaseId == _targetReleaseId;
    }
}
