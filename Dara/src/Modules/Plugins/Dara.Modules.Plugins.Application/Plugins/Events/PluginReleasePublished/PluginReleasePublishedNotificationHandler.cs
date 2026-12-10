using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Plugins.Application.Installations.InternalCommands.UpdateInstallationTarget;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Subscribers;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginReleasePublished;

// runs in the outbox loop after the save: one queued command per installation on a client of the account that owns the
// plugin; installations of other accounts wait for a consent
public class PluginReleasePublishedNotificationHandler : IDomainEventNotificationHandler<PluginReleasePublishedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IReadModel _readModel;

    public PluginReleasePublishedNotificationHandler(IInternalCommandScheduler commandScheduler, IReadModel readModel)
    {
        _commandScheduler = commandScheduler;
        _readModel = readModel;
    }

    public async Task HandleAsync(PluginReleasePublishedNotification notification)
    {
        var domainEvent = notification.DomainEvent;

        var installations = await (
            from installation in _readModel.Query<PluginInstallation>()
            join plugin in _readModel.Query<Plugin>() on installation.PluginId equals plugin.Id
            join subscriber in _readModel.Query<PluginSubscriber>() on installation.SubscriberId equals subscriber.Id
            where plugin.Id == domainEvent.PluginId && subscriber.UserId == plugin.OwnerId
            select new { installation.Id, installation.SubscriberId }).ToListAsync();

        foreach (var installation in installations)
        {
            await _commandScheduler.EnqueueAsync(new UpdateInstallationTargetCommand(
                installation.SubscriberId.Value, installation.Id.Value, domainEvent.ReleaseId.Value));
        }
    }
}
