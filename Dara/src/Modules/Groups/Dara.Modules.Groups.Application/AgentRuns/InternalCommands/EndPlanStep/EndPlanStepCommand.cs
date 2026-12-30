using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.MemberToolCalls;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.EndPlanStep;

// internal, queued when the tool call of the step ended in any status
internal record EndPlanStepCommand(Guid AgentRunId, Guid ToolCallId, MemberToolCallStatus Status, string? FailureReason) : IOrderedInternalCommand
{
    // queued commands of one run run in order
    [JsonIgnore]
    public string OrderingKey => $"run:{AgentRunId}";
}
