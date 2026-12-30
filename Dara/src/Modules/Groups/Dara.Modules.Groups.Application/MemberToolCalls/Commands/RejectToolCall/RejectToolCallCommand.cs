using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Commands.RejectToolCall;

// the executor ran nothing, for example the method was disabled in the meantime
public record RejectToolCallCommand(Guid ToolCallId, Guid ExecutorId, string Reason) : ICommand;
