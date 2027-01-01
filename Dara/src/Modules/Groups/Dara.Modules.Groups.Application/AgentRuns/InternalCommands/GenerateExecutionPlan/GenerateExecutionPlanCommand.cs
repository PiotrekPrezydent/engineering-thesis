using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.GenerateExecutionPlan;

// internal, queued when the run started
internal record GenerateExecutionPlanCommand(Guid AgentRunId, Guid AgentOwnerId) : IOrderedInternalCommand, IConcurrencyLimitedInternalCommand
{
    public const string ModelCallsConcurrencyGroup = "model-calls";

    // the plans of one account are made one after another, so a slow model of its own takes only one place of the limit below
    [JsonIgnore]
    public string OrderingKey => $"model-calls-of:{AgentOwnerId}";

    // calls of models share one limit of the module
    [JsonIgnore]
    public string ConcurrencyGroup => ModelCallsConcurrencyGroup;
}
