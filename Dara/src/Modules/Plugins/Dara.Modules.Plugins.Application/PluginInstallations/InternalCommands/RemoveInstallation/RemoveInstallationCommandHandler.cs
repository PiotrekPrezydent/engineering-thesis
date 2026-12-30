using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.RemoveInstallation;

internal class RemoveInstallationCommandHandler : ICommandHandler<RemoveInstallationCommand>
{
    private readonly IPluginInstallationRepository _installations;

    public RemoveInstallationCommandHandler(IPluginInstallationRepository installations)
    {
        _installations = installations;
    }

    public async Task HandleAsync(RemoveInstallationCommand command)
    {
        // the user may have uninstalled it in the meantime
        var installation = await _installations.FindByIdAsync(new PluginInstallationId(command.InstallationId));
        if (installation is null)
        {
            return;
        }

        installation.Remove();
        _installations.Remove(installation);
    }
}
