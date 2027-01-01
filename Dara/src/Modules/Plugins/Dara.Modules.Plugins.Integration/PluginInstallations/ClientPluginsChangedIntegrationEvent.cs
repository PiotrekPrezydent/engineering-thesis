using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Plugins.Integration.PluginInstallations;

// the plugins of one client changed; the api tells the clients of its account by signalr: the client asks for its state over
// http, the panel reads its page again
public record ClientPluginsChangedIntegrationEvent : IntegrationEventBase
{
    public Guid UserId { get; init; }
    public Guid ClientId { get; init; }

    public ClientPluginsChangedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid userId, Guid clientId) : base(eventId, occurredOn)
    {
        UserId = userId;
        ClientId = clientId;
    }
}
