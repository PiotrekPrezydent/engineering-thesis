using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.AbortRunWithoutMembers;

// internal, queued when a member left the group of the run or was removed from it
public record AbortRunWithoutMembersCommand(Guid AgentRunId) : IOrderedInternalCommand
{
    // queued commands of one run run in order
    [JsonIgnore]
    public string OrderingKey => $"run:{AgentRunId}";
}
