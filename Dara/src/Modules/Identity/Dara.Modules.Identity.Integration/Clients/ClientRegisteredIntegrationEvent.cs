using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Identity.Integration.Clients;

// a new client of an account, its main client too; Kind is one of ClientKinds
public record ClientRegisteredIntegrationEvent : IntegrationEventBase
{
    public Guid ClientId { get; }
    public Guid UserId { get; }
    public string Kind { get; }
    public string Name { get; }
    public bool IsMain { get; }

    public ClientRegisteredIntegrationEvent(Guid eventId, DateTime occurredOn, Guid clientId, Guid userId, string kind, string name, bool isMain) : base(eventId, occurredOn)
    {
        ClientId = clientId;
        UserId = userId;
        Kind = kind;
        Name = name;
        IsMain = isMain;
    }
}
