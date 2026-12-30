using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.UpdateInstallationTarget;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginReleasePublished;

// one queued command per installation, which decides itself whether it follows the author
internal class UpdateInstallationTargetsNotificationHandler : IDomainEventNotificationHandler<PluginReleasePublishedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IReadModel _readModel;

    public UpdateInstallationTargetsNotificationHandler(IInternalCommandScheduler commandScheduler, IReadModel readModel)
    {
        _commandScheduler = commandScheduler;
        _readModel = readModel;
    }

    public async Task HandleAsync(PluginReleasePublishedNotification notification)
    {
        var domainEvent = notification.DomainEvent;

        var installations = await _readModel.Query<PluginInstallation>()
            .Where(i => i.PluginId == domainEvent.PluginId)
            .Select(i => new { i.Id, i.SubscriberId })
            .ToListAsync();

        foreach (var installation in installations)
        {
            await _commandScheduler.EnqueueAsync(new UpdateInstallationTargetCommand(
                installation.SubscriberId.Value, installation.Id.Value, domainEvent.ReleaseId.Value));
        }
    }
}
