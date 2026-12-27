using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.TimeOutPlanGeneration;

// the timeout worker sends it for every overdue run, each in its own transaction
public record TimeOutPlanGenerationCommand(Guid AgentRunId) : ICommand;
