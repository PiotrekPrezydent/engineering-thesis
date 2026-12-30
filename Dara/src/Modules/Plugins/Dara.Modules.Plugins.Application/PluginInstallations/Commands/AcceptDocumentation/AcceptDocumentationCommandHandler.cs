using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;
using Dara.Modules.Plugins.Domain.Plugins.Releases;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.AcceptDocumentation;

internal class AcceptDocumentationCommandHandler : ICommandHandler<AcceptDocumentationCommand>
{
    private readonly IPluginInstallationRepository _installations;
    private readonly IPluginRepository _plugins;

    public AcceptDocumentationCommandHandler(IPluginInstallationRepository installations, IPluginRepository plugins)
    {
        _installations = installations;
        _plugins = plugins;
    }

    public async Task HandleAsync(AcceptDocumentationCommand command)
    {
        var installation = await _installations.GetOwnedAsync(command.InstallationId, command.ClientId);
        var plugin = await _plugins.GetByIdAsync(installation.PluginId);

        installation.AcceptDocumentation(plugin, new PluginDocumentationId(command.DocumentationId));
    }
}
