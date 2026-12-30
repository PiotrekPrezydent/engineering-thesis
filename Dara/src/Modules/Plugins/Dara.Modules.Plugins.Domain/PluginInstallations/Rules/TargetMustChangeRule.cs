using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Rules;

public class TargetMustChangeRule : IBusinessRule
{
    private readonly PluginInstallation _installation;
    private readonly PluginReleaseId _releaseId;
    private readonly PluginDocumentationId _documentationId;

    public TargetMustChangeRule(PluginInstallation installation, PluginReleaseId releaseId, PluginDocumentationId documentationId)
    {
        _installation = installation;
        _releaseId = releaseId;
        _documentationId = documentationId;
    }

    public string Message => "Installation already targets this release with this documentation";

    public bool IsBroken()
    {
        return _releaseId == _installation.TargetReleaseId && _documentationId == _installation.TargetDocumentationId;
    }
}
