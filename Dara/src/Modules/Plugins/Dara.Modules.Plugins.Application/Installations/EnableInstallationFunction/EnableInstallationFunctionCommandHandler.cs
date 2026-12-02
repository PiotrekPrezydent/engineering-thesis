using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Installations.EnableInstallationFunction;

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
