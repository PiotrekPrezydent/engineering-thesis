using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Identity.Integration.Clients;

// final: the session of the client has ended already; the host refuses its token and closes its hub connections;
// Kind is one of ClientKinds; the main client of the account always stays, so it can take over what the revoked one owned
public record ClientRevokedIntegrationEvent : IntegrationEventBase
{
    public Guid ClientId { get; }
    public Guid UserId { get; }
    public string Kind { get; }
    public Guid MainClientId { get; }

    public ClientRevokedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid clientId, Guid userId, string kind, Guid mainClientId) : base(eventId, occurredOn)
    {
        ClientId = clientId;
        UserId = userId;
        Kind = kind;
        MainClientId = mainClientId;
    }
}
