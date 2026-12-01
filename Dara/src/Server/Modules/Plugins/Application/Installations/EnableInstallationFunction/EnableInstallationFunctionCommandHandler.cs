using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Installations.EnableInstallationFunction;

public class EnableInstallationFunctionCommandHandler : ICommandHandler<EnableInstallationFunctionCommand>
{
    private readonly IPluginInstallationRepository _installations;

    public EnableInstallationFunctionCommandHandler(IPluginInstallationRepository installations)
    {
        _installations = installations;
    }

    public async Task HandleAsync(EnableInstallationFunctionCommand command)
    {
        var installation = await _installations.GetByIdAsync(new PluginInstallationId(command.InstallationId));
        installation.EnableFunction(command.FunctionName);
    }
}
