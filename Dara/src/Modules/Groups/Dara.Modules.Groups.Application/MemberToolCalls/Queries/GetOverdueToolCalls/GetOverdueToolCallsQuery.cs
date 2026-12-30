using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetOverdueToolCalls;

// for the timeout worker: waiting calls created before the limit
internal record GetOverdueToolCallsQuery(DateTime CreatedBefore) : IQuery<List<OverdueToolCallDto>>;
