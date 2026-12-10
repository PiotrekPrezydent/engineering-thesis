using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.RejectExecutionPlan;

// decide_agent_run_plan guards it, the run checks the author once more
public record RejectExecutionPlanCommand(Guid AgentRunId, Guid DeciderId) : ICommand;
