using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Subscribers;
using Dara.Modules.Plugins.Integration.PluginInstallations;
using Dara.Modules.Plugins.Integration.Tools;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Events.PluginInstallationChanged;

// runs in the outbox loop after the save: publishes the current state of the installation and tells the clients of the account
internal class PublishInstalledFunctionsNotificationHandler : IDomainEventNotificationHandler<PluginInstallationChangedNotification>
{
    private readonly IReadModel _readModel;
    private readonly IEventBus _eventBus;
    private readonly IOutboxMessageContext _messageContext;

    public PublishInstalledFunctionsNotificationHandler(IReadModel readModel, IEventBus eventBus, IOutboxMessageContext messageContext)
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
        var userId = await _readModel.Query<PluginSubscriber>().Where(s => s.Id == domainEvent.SubscriberId).Select(s => s.UserId).SingleAsync();

        await _eventBus.PublishAsync(new InstalledPluginFunctionsChangedIntegrationEvent(
            notification.EventIdOf<InstalledPluginFunctionsChangedIntegrationEvent>(), domainEvent.OccurredOn, clientId, domainEvent.InstallationId.Value, _messageContext.Sequence, tools));
        await _eventBus.PublishAsync(new ClientPluginsChangedIntegrationEvent(
            notification.EventIdOf<ClientPluginsChangedIntegrationEvent>(), domainEvent.OccurredOn, userId.Value, clientId));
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
