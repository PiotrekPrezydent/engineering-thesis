using Dara.Server.BuildingBlocks.Integration;

namespace Dara.Server.Modules.Plugins.Integration;

// the whole state of one installation as the model may see it, an empty list after removal with a newer version
public record InstalledPluginFunctionsChangedIntegrationEvent : IntegrationEventBase
{
    public Guid ClientId { get; init; }
    public Guid PluginInstallationId { get; init; }

    // grows with every change of the installation, an older state can come after a newer one
    public int Version { get; init; }

    public IReadOnlyList<ToolDto> Functions { get; init; }

    public InstalledPluginFunctionsChangedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid clientId, Guid pluginInstallationId, int version, IReadOnlyList<ToolDto> functions) : base(eventId, occurredOn)
    {
        ClientId = clientId;
        PluginInstallationId = pluginInstallationId;
        Version = version;
        Functions = functions;
    }
}
