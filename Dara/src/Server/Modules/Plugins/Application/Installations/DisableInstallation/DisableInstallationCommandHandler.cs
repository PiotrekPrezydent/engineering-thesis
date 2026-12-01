using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Installations.DisableInstallation;

public class DisableInstallationCommandHandler : ICommandHandler<DisableInstallationCommand>
{
    private readonly IPluginInstallationRepository _installations;

    public DisableInstallationCommandHandler(IPluginInstallationRepository installations)
    {
        _installations = installations;
    }

    public async Task HandleAsync(DisableInstallationCommand command)
    {
        var installation = await _installations.GetByIdAsync(new PluginInstallationId(command.InstallationId));
        installation.Disable();
    }
}
