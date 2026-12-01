using System.Text.Json.Serialization;
using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Integration;

namespace Dara.Server.Modules.Orchestration.Application.Participants.ReplaceInstallationTools;

// the tools stay in the flat published language of plugins, so the queued command is plain json
public record ReplaceInstallationToolsCommand(Guid ParticipantId, Guid InstallationId, int Version, IReadOnlyList<ToolDto> Tools)
    : IOrderedInternalCommand
{
    // queued commands of one participant run in order
    [JsonIgnore]
    public string OrderingKey => $"participant:{ParticipantId}";
}
