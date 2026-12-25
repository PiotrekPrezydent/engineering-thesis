using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentRuns.Commands.CancelAgentRun;

// the author or the owner of the group stops the run while the model plans, while the plan waits or while it runs
public record CancelAgentRunCommand(Guid AgentRunId, Guid RequesterId) : ICommand;
