using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Installations.SetInstallationVariable;

public class SetInstallationVariableCommandHandler : ICommandHandler<SetInstallationVariableCommand>
{
    private readonly IPluginInstallationRepository _installations;
    private readonly IPluginRepository _plugins;

    public SetInstallationVariableCommandHandler(IPluginInstallationRepository installations, IPluginRepository plugins)
    {
        _installations = installations;
        _plugins = plugins;
    }

    public async Task HandleAsync(SetInstallationVariableCommand command)
    {
        var installation = await _installations.GetByIdAsync(new PluginInstallationId(command.InstallationId));
        var plugin = await _plugins.GetByIdAsync(installation.PluginId);
        installation.SetVariable(plugin, new PluginVariableId(command.VariableId), command.ValueJson);
    }
}
