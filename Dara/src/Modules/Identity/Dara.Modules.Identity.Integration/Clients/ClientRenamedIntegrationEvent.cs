using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Identity.Integration.Clients;

// SourceSequence grows with every event of identity, so a reader tells the newer of two names
public record ClientRenamedIntegrationEvent : IntegrationEventBase
{
    public Guid ClientId { get; }
    public Guid UserId { get; }
    public long SourceSequence { get; }
    public string Name { get; }

    public ClientRenamedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid clientId, Guid userId, long sourceSequence, string name) : base(eventId, occurredOn)
    {
        ClientId = clientId;
        UserId = userId;
        SourceSequence = sourceSequence;
        Name = name;
    }
}
