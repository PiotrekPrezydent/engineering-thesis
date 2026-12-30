using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.TimeOutPlanGeneration;

// the timeout worker sends it for every overdue run, each in its own transaction
internal record TimeOutPlanGenerationCommand(Guid AgentRunId) : ICommand;
