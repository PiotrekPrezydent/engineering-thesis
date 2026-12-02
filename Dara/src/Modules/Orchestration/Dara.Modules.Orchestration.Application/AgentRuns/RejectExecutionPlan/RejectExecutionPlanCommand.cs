using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Orchestration.Application.AgentRuns.RejectExecutionPlan;

public record RejectExecutionPlanCommand(Guid AgentRunId, Guid DeciderId) : ICommand;
