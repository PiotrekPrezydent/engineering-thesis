using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Installations.EnableInstallation;

public class EnableInstallationCommandHandler : ICommandHandler<EnableInstallationCommand>
{
    private readonly IPluginInstallationRepository _installations;

    public EnableInstallationCommandHandler(IPluginInstallationRepository installations)
    {
        _installations = installations;
    }

    public async Task HandleAsync(EnableInstallationCommand command)
    {
        var installation = await _installations.GetByIdAsync(new PluginInstallationId(command.InstallationId));
        installation.Enable();
    }
}
