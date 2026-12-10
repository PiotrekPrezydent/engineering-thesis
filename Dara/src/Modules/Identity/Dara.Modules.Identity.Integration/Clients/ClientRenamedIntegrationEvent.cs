using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Identity.Integration.Clients;

public record ClientRenamedIntegrationEvent : IntegrationEventBase
{
    public Guid ClientId { get; }
    public Guid UserId { get; }
    public string Name { get; }

    public ClientRenamedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid clientId, Guid userId, string name) : base(eventId, occurredOn)
    {
        ClientId = clientId;
        UserId = userId;
        Name = name;
    }
}
