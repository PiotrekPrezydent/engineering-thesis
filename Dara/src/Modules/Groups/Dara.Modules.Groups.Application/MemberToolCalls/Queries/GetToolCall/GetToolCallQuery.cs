using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetToolCall;

// get_member_tool_call guards the reading; null for a call that does not exist
public record GetToolCallQuery(Guid ToolCallId) : IQuery<ToolCallDto?>;
