using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Installations.DisableInstallationFunction;

public class DisableInstallationFunctionCommandHandler : ICommandHandler<DisableInstallationFunctionCommand>
{
    private readonly IPluginInstallationRepository _installations;

    public DisableInstallationFunctionCommandHandler(IPluginInstallationRepository installations)
    {
        _installations = installations;
    }

    public async Task HandleAsync(DisableInstallationFunctionCommand command)
    {
        var installation = await _installations.GetByIdAsync(new PluginInstallationId(command.InstallationId));
        installation.DisableFunction(command.FunctionName);
    }
}
