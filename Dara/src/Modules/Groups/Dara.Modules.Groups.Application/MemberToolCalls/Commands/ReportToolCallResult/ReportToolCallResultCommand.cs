using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Commands.ReportToolCallResult;

// the executor ran the method, well or badly; a null result for a method without one
public record ReportToolCallResultCommand(Guid ToolCallId, Guid ExecutorId, bool Succeeded, string? ResultJson, string? Error) : ICommand;
