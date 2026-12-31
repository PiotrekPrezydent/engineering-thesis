using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.AgentRuns.InternalCommands.AbortRunWithoutMembers;

// internal, queued when a member left the group of the run, was removed from it or its client was revoked. Not ordered
// with the other commands of the run: it would wait for the model that makes the plan, which it is meant to interrupt
internal record AbortRunWithoutMembersCommand(Guid AgentRunId) : ICommand;
