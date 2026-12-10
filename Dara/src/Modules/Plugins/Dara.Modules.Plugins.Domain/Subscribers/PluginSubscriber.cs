using Dara.Modules.Plugins.Domain.Common;

namespace Dara.Modules.Plugins.Domain.Subscribers;

// a client of identity that may have plugins, only plugin hosts get here; it goes with its installations when the client
// is revoked
public class PluginSubscriber : Entity, IAggregateRoot
{
    public ClientId Id { get; private set; }

    // the account of the client, a new release reaches at once only the clients of the account that owns the plugin
    public UserId UserId { get; private set; }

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
}
