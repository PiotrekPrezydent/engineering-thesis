using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.Subscribers.Events;

namespace Dara.Modules.Plugins.Domain.Subscribers;

// a client of identity that may have plugins, only plugin hosts get here; a revoked one stays without
// installations, so a registration that comes after the revocation does not bring it back
public class PluginSubscriber : Entity, IAggregateRoot
{
    public ClientId Id { get; private set; }

    // the account of the client, a new release reaches at once only the clients of the account that owns the plugin
    public UserId UserId { get; private set; }

    public bool IsRevoked { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private PluginSubscriber() { }
#pragma warning restore CS8618

    private PluginSubscriber(ClientId id, UserId userId)
    {
        Id = id;
        UserId = userId;
    }

    public static PluginSubscriber Register(ClientId clientId, UserId userId)
    {
        return new PluginSubscriber(clientId, userId);
    }

    // final, a repeat changes nothing
    public void Revoke()
    {
        if (IsRevoked)
            return;

        IsRevoked = true;
        AddDomainEvent(new PluginSubscriberRevokedDomainEvent(Id));
    }
}
