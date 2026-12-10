using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Modules.Plugins.Application.Installations.InternalCommands.RepublishInstallation;

public class RepublishInstallationCommandHandler : ICommandHandler<RepublishInstallationCommand>
{
    private readonly IPluginInstallationRepository _installations;

    public RepublishInstallationCommandHandler(IPluginInstallationRepository installations)
    {
        _installations = installations;
    }

    public async Task HandleAsync(RepublishInstallationCommand command)
    {
        var installation = await _installations.FindByIdAsync(new PluginInstallationId(command.InstallationId));
        installation?.Republish();
    }
}
