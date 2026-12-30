using Dara.BuildingBlocks.Integration;

namespace Dara.Modules.Plugins.Integration.PluginInstallations;

// the plugins of one client changed; the api tells the client by signalr and the client asks for its state over http
public record ClientPluginsChangedIntegrationEvent : IntegrationEventBase
{
    public Guid ClientId { get; init; }

    public ClientPluginsChangedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid clientId) : base(eventId, occurredOn)
    {
        ClientId = clientId;
    }
}
