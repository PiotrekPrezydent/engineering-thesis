using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;

namespace Dara.Server.Modules.Plugins.Application.Cascades.RepublishInstallation;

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
