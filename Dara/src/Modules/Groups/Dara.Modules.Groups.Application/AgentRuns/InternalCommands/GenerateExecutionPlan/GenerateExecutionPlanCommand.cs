using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.GenerateExecutionPlan;

// internal, queued when the run started
internal record GenerateExecutionPlanCommand(Guid AgentRunId) : IOrderedInternalCommand, IConcurrencyLimitedInternalCommand
{
    public const string ModelCallsConcurrencyGroup = "model-calls";

    // queued commands of one run run in order
    [JsonIgnore]
    public string OrderingKey => $"run:{AgentRunId}";

    // calls of models share one limit of the module
    [JsonIgnore]
    public string ConcurrencyGroup => ModelCallsConcurrencyGroup;
}
