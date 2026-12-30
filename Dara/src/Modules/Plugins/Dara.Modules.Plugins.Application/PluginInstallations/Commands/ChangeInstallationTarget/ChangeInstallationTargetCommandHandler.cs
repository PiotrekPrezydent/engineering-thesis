using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.ChangeInstallationTarget;

internal class ChangeInstallationTargetCommandHandler : ICommandHandler<ChangeInstallationTargetCommand>
{
    private readonly IPluginInstallationRepository _installations;
    private readonly IPluginRepository _plugins;

    public ChangeInstallationTargetCommandHandler(IPluginInstallationRepository installations, IPluginRepository plugins)
    {
        _installations = installations;
        _plugins = plugins;
    }

    public async Task HandleAsync(ChangeInstallationTargetCommand command)
    {
        var installation = await _installations.GetOwnedAsync(command.InstallationId, command.ClientId);
        var plugin = await _plugins.GetByIdAsync(installation.PluginId);

        installation.ChangeTarget(plugin, new PluginReleaseId(command.TargetReleaseId), new PluginDocumentationId(command.TargetDocumentationId));
    }
}
