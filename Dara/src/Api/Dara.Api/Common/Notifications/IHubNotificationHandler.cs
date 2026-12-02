using Dara.BuildingBlocks.Integration;

namespace Dara.Api.Common.Notifications;

public interface IHubNotificationHandler<in TEvent> where TEvent : IIntegrationEvent
{
    public Task HandleAsync(TEvent notification, CancellationToken cancellationToken);
}