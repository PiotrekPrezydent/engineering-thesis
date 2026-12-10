using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.AgentRuns.Mapping;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetAssignedToolCalls;

// read by the index (MemberId, Status); the installation and the method key come from the called tool
public class GetAssignedToolCallsQueryHandler : IQueryHandler<GetAssignedToolCallsQuery, List<AssignedToolCallDto>>
{
    private readonly IReadModel _readModel;

    public GetAssignedToolCallsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<AssignedToolCallDto>> HandleAsync(GetAssignedToolCallsQuery query)
    {
        var memberId = new MemberId(query.MemberId);
        var toolCalls = await _readModel.Query<MemberToolCall>()
            .Where(c => c.MemberId == memberId && c.Status == MemberToolCallStatus.Waiting)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync();

        return toolCalls
            .Select(c => new AssignedToolCallDto(c.Id.Value, c.AgentRunId?.Value, c.Tool.InstallationId.Value, c.Tool.MethodKey,
                PlanStepMapper.ResolvedArgumentsJson(c.Arguments)))
            .ToList();
    }
}
