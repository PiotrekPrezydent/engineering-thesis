using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Messaging;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Integration.Clients;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Application.Clients.Events.ClientRevoked;

internal class PublishClientRevokedNotificationHandler : IDomainEventNotificationHandler<ClientRevokedNotification>
{
    private readonly IEventBus _eventBus;
    private readonly IReadModel _readModel;

    public PublishClientRevokedNotificationHandler(IEventBus eventBus, IReadModel readModel)
    {
        _eventBus = eventBus;
        _readModel = readModel;
    }

    public async Task HandleAsync(ClientRevokedNotification notification)
    {
        var domainEvent = notification.DomainEvent;
        var mainClientId = await _readModel.Query<Client>().Where(c => c.UserId == domainEvent.UserId && c.IsMain).Select(c => c.Id).SingleAsync();
        await _eventBus.PublishAsync(new ClientRevokedIntegrationEvent(notification.EventIdOf<ClientRevokedIntegrationEvent>(), domainEvent.OccurredOn,
            domainEvent.ClientId.Value, domainEvent.UserId.Value, domainEvent.Kind.ToString(), mainClientId.Value));
    }
}
