using Dara.BuildingBlocks.Integration;
using Dara.Modules.Plugins.Integration.Tools;

namespace Dara.Modules.Plugins.Integration.PluginInstallations;

// the whole state of one installation as the model may see it, an empty list after removal
public record InstalledPluginFunctionsChangedIntegrationEvent : IntegrationEventBase
{
    public Guid ClientId { get; init; }
    public Guid PluginInstallationId { get; init; }

    // grows with every state of the installation, an older state can come after a newer one
    public long SourceSequence { get; init; }

    public IReadOnlyList<ToolDto> Functions { get; init; }

    public InstalledPluginFunctionsChangedIntegrationEvent(Guid eventId, DateTime occurredOn, Guid clientId, Guid pluginInstallationId, long sourceSequence, IReadOnlyList<ToolDto> functions) : base(eventId, occurredOn)
    {
        ClientId = clientId;
        PluginInstallationId = pluginInstallationId;
        SourceSequence = sourceSequence;
        Functions = functions;
    }
}
