using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Installations.ResetInstallationVariable;

public class ResetInstallationVariableCommandHandler : ICommandHandler<ResetInstallationVariableCommand>
{
    private readonly IPluginInstallationRepository _installations;

    public ResetInstallationVariableCommandHandler(IPluginInstallationRepository installations)
    {
        _installations = installations;
    }

    public async Task HandleAsync(ResetInstallationVariableCommand command)
    {
        var installation = await _installations.GetByIdAsync(new PluginInstallationId(command.InstallationId));
        installation.ResetVariable(new PluginVariableId(command.VariableId));
    }
}
