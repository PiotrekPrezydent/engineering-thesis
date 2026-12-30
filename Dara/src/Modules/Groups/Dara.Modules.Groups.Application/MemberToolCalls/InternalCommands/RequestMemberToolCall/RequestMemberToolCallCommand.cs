using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.RequestMemberToolCall;

// internal, queued when a step of the plan is ready; the tool call id comes from the plan
internal record RequestMemberToolCallCommand(Guid AgentRunId, Guid ToolCallId) : IOrderedInternalCommand
{
    // queued commands of one run run in order
    [JsonIgnore]
    public string OrderingKey => $"run:{AgentRunId}";
}
