using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.Modules.Plugins.Application.PluginInstallations.InternalCommands.UpdateInstallationDocumentation;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.Plugins.Events.PluginDocumentationChanged;

// one queued command per installation, which decides itself whether it follows the author
internal class UpdateInstallationDocumentationNotificationHandler : IDomainEventNotificationHandler<PluginDocumentationChangedNotification>
{
    private readonly IInternalCommandScheduler _commandScheduler;
    private readonly IReadModel _readModel;

    public UpdateInstallationDocumentationNotificationHandler(IInternalCommandScheduler commandScheduler, IReadModel readModel)
    {
        _commandScheduler = commandScheduler;
        _readModel = readModel;
    }

    public async Task HandleAsync(PluginDocumentationChangedNotification notification)
    {
        var pluginId = notification.DomainEvent.PluginId;

        var installations = await _readModel.Query<PluginInstallation>()
            .Where(i => i.PluginId == pluginId)
            .Select(i => new { i.Id, i.SubscriberId })
            .ToListAsync();

        foreach (var installation in installations)
        {
            await _commandScheduler.EnqueueAsync(new UpdateInstallationDocumentationCommand(installation.SubscriberId.Value, installation.Id.Value));
        }
    }
}
