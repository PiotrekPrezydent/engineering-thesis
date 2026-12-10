using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetOverdueToolCalls;

// read by the index (Status, CreatedAt), the oldest first and at most one batch, the worker asks again for the rest
public class GetOverdueToolCallsQueryHandler : IQueryHandler<GetOverdueToolCallsQuery, List<OverdueToolCallDto>>
{
    private const int BatchSize = 100;

    private readonly IReadModel _readModel;

    public GetOverdueToolCallsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<OverdueToolCallDto>> HandleAsync(GetOverdueToolCallsQuery query)
    {
        var ids = await _readModel.Query<MemberToolCall>()
            .Where(c => c.Status == MemberToolCallStatus.Waiting && c.CreatedAt < query.CreatedBefore)
            .OrderBy(c => c.CreatedAt)
            .Take(BatchSize)
            .Select(c => c.Id)
            .ToListAsync();

        return ids.Select(id => new OverdueToolCallDto(id.Value)).ToList();
    }
}
