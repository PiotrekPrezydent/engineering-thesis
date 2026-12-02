using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Orchestration.Application.AgentRuns.ApproveExecutionPlan;

public record ApproveExecutionPlanCommand(Guid AgentRunId, Guid DeciderId) : ICommand;
