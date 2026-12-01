using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.BuildingBlocks.Application.Events;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Cascades.AutoUpdateInstallation;

// runs in the outbox loop after the save: one queued command per installation that follows new releases
public class PluginReleasePublishedNotificationHandler : IDomainEventNotificationHandler<PluginReleasePublishedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IPluginRepository _plugins;
    private readonly IPluginInstallationRepository _installations;

    public PluginReleasePublishedNotificationHandler(IInternalCommandScheduler commandScheduler, IPluginRepository plugins, IPluginInstallationRepository installations)
    {
        _commandScheduler = commandScheduler;
        _plugins = plugins;
        _installations = installations;
    }

    public async Task HandleAsync(PluginReleasePublishedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var plugin = await _plugins.GetByIdAsync(domainEvent.PluginId);
        if (!plugin.AllowsAutoUpdate)
        {
            return;
        }

        foreach (var installation in (await _installations.GetByPluginAsync(plugin.Id)).Where(i => i.AutoUpdate))
        {
            await _commandScheduler.EnqueueAsync(new AutoUpdateInstallationCommand(installation.ClientId.Value, installation.Id.Value, domainEvent.ReleaseId.Value));
        }
    }
}
