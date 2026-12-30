using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.MemberToolCalls.InternalCommands.TimeOutToolCall;

// the timeout worker sends it for every overdue call, each in its own transaction
internal record TimeOutToolCallCommand(Guid ToolCallId) : ICommand;
