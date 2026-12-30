using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Commands.CancelToolCall;

// internal, queued when the run of the call was cancelled or aborted
internal record CancelToolCallCommand(Guid ToolCallId) : ICommand;
