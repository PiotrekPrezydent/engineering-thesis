using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Identity.Integration.Clients;

// final: the session of the client has ended already; the host refuses its token and closes its hub connections;
// Kind is one of ClientKinds
public record ClientRevokedIntegrationEvent : IntegrationEventBase
{
    public Guid ClientId { get; }
    public Guid UserId { get; }
    public string Kind { get; }

    public ClientRevokedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid clientId, Guid userId, string kind) : base(eventId, occurredOn)
    {
        ClientId = clientId;
        UserId = userId;
        Kind = kind;
    }
}
