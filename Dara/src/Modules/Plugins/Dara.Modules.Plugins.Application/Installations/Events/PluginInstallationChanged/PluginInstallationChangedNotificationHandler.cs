using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Integration.Installations;
using Dara.Modules.Plugins.Integration.Tools;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.Installations.Events.PluginInstallationChanged;

// runs in the outbox loop after the save: publishes the current state of the installation and tells the client
public class PluginInstallationChangedNotificationHandler : IDomainEventNotificationHandler<PluginInstallationChangedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IEventBus _eventBus;
    private readonly OutboxMessageContext _messageContext;

    public PluginInstallationChangedNotificationHandler(IReadModel readModel, IEventBus eventBus, OutboxMessageContext messageContext)
    {
        _readModel = readModel;
        _eventBus = eventBus;
        _messageContext = messageContext;
    }

    public async Task HandleAsync(PluginInstallationChangedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var clientId = domainEvent.SubscriberId.Value;
        var tools = await GetToolsAsync(domainEvent.InstallationId);

        await _eventBus.PublishAsync(new InstalledPluginFunctionsChangedIntegrationEvent(
            notification.EventIdOf<InstalledPluginFunctionsChangedIntegrationEvent>(), domainEvent.OccurredOn, clientId, domainEvent.InstallationId.Value, _messageContext.Sequence, tools));
        await _eventBus.PublishAsync(new ClientPluginsChangedIntegrationEvent(notification.EventIdOf<ClientPluginsChangedIntegrationEvent>(), domainEvent.OccurredOn, clientId));
    }

    // none after the removal
    private async Task<List<ToolDto>> GetToolsAsync(PluginInstallationId installationId)
    {
        var installation = await _readModel.Query<PluginInstallation>().SingleOrDefaultAsync(i => i.Id == installationId);
        if (installation is null)
        {
            return [];
        }

        var plugins = await _readModel.GetPluginsOfAsync([installation]);
        return InstallationSettingsResolver.GetTools(installation, plugins[installation.PluginId]);
    }
}
