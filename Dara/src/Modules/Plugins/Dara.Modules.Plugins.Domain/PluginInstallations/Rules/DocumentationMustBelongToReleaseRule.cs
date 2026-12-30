using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Domain.PluginInstallations.Rules;

public class DocumentationMustBelongToReleaseRule : IBusinessRule
{
    private readonly Plugin _plugin;
    private readonly PluginReleaseId _releaseId;
    private readonly PluginDocumentationId _documentationId;

    public DocumentationMustBelongToReleaseRule(Plugin plugin, PluginReleaseId releaseId, PluginDocumentationId documentationId)
    {
        _plugin = plugin;
        _releaseId = releaseId;
        _documentationId = documentationId;
    }

    public string Message => "Release has no such documentation";

    public bool IsBroken()
    {
        return _plugin.FindDocumentation(_documentationId)?.ReleaseId != _releaseId;
    }
}
