using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Orchestration.Application.AgentRuns.StartAgentRun;

public record StartAgentRunCommand(Guid MessageId, Guid GroupId, Guid AuthorId, string Message) : IOrderedInternalCommand
{
    // queued commands of one group run in order
    [JsonIgnore]
    public string OrderingKey => $"group:{GroupId}";
}
