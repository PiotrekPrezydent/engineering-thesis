using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.ChangeInstallationSettings;

internal class ChangeInstallationSettingsCommandHandler : ICommandHandler<ChangeInstallationSettingsCommand>
{
    private readonly IPluginInstallationRepository _installations;
    private readonly IPluginRepository _plugins;

    public ChangeInstallationSettingsCommandHandler(IPluginInstallationRepository installations, IPluginRepository plugins)
    {
        _installations = installations;
        _plugins = plugins;
    }

    public async Task HandleAsync(ChangeInstallationSettingsCommand command)
    {
        var settings = command.Settings.Select(s => s.ToSetting()).ToList();
        var installation = await _installations.GetOwnedAsync(command.InstallationId, command.ClientId);
        var plugin = await _plugins.GetByIdAsync(installation.PluginId);

        installation.ChangeSettings(plugin, settings);
    }
}
