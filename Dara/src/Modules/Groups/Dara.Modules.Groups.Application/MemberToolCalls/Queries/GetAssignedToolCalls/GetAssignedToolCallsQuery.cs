using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetAssignedToolCalls;

// the inbox of a device: the calls that wait for the client of the request, the oldest first
public record GetAssignedToolCallsQuery(Guid MemberId) : IQuery<List<AssignedToolCallDto>>;
