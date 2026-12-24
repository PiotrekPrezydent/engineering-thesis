using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Plugins.Application.Installations.InternalCommands.UpdateInstallationDocumentation;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Subscribers;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginDocumentationChanged;

// runs in the outbox loop after the save: one queued command per installation on a client of the account that owns the
// plugin; the descriptions go to the model, so installations of other accounts wait for a consent, as with a release
public class PluginDocumentationChangedNotificationHandler : IDomainEventNotificationHandler<PluginDocumentationChangedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IReadModel _readModel;

    public PluginDocumentationChangedNotificationHandler(IInternalCommandScheduler commandScheduler, IReadModel readModel)
    {
        _commandScheduler = commandScheduler;
        _readModel = readModel;
    }

    public async Task HandleAsync(PluginDocumentationChangedNotification notification)
    {
        var pluginId = notification.DomainEvent.PluginId;

        var installations = await (
            from installation in _readModel.Query<PluginInstallation>()
            join plugin in _readModel.Query<Plugin>() on installation.PluginId equals plugin.Id
            join subscriber in _readModel.Query<PluginSubscriber>() on installation.SubscriberId equals subscriber.Id
            where plugin.Id == pluginId && subscriber.UserId == plugin.OwnerId
            select new { installation.Id, installation.SubscriberId }).ToListAsync();

        foreach (var installation in installations)
        {
            await _commandScheduler.EnqueueAsync(new UpdateInstallationDocumentationCommand(installation.SubscriberId.Value, installation.Id.Value));
        }
    }
}
