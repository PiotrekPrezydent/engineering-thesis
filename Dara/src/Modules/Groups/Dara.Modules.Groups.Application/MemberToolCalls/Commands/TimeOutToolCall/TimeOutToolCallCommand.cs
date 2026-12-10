using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Commands.TimeOutToolCall;

// the timeout worker sends it for every overdue call, each in its own transaction
public record TimeOutToolCallCommand(Guid ToolCallId) : ICommand;
