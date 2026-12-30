using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.AbortAgentRun;

// internal, queued when the group of the run was deleted. Not ordered with the other commands of the run: it would wait
// for the model that makes the plan, which it is meant to interrupt
internal record AbortAgentRunCommand(Guid AgentRunId, string Reason) : ICommand;
