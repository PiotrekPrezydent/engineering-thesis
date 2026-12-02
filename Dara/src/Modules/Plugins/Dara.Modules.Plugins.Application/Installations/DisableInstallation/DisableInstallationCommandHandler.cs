using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Installations.DisableInstallation;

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
