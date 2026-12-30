using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Subscribers;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Commands.InstallPlugin;

internal class InstallPluginCommandHandler : ICommandHandler<InstallPluginCommand, Guid>
{
    private readonly IPluginSubscriberRepository _subscribers;
    private readonly IPluginRepository _plugins;
    private readonly IPluginInstallationRepository _installations;

    public InstallPluginCommandHandler(IPluginSubscriberRepository subscribers, IPluginRepository plugins, IPluginInstallationRepository installations)
    {
        _subscribers = subscribers;
        _plugins = plugins;
        _installations = installations;
    }

    public async Task<Guid> HandleAsync(InstallPluginCommand command)
    {
        var subscriber = await _subscribers.FindByIdAsync(new ClientId(command.ClientId))
            ?? throw new ClientNotYetRegisteredException(command.ClientId);
        var plugin = await _plugins.GetByIdAsync(new PluginId(command.PluginId));
        if (await _installations.ExistsAsync(subscriber.Id, plugin.Id))
        {
            throw new PluginAlreadyInstalledException(command.ClientId, command.PluginId);
        }

        var installation = PluginInstallation.Create(subscriber, plugin);
        await _installations.AddAsync(installation);

        return installation.Id.Value;
    }
}
