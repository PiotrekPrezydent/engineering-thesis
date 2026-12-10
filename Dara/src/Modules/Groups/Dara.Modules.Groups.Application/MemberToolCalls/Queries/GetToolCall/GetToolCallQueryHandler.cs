using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.AgentRuns.Mapping;
using Dara.Modules.Groups.Application.MemberToolCalls.Queries.Dtos;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.MemberToolCalls.Queries.GetToolCall;

// the call with its result and the name of its executor
public class GetToolCallQueryHandler : IQueryHandler<GetToolCallQuery, ToolCallDto?>
{
    private readonly IReadModel _readModel;

    public GetToolCallQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<ToolCallDto?> HandleAsync(GetToolCallQuery query)
    {
        var toolCallId = new MemberToolCallId(query.ToolCallId);
        var toolCall = await _readModel.Query<MemberToolCall>().FirstOrDefaultAsync(c => c.Id == toolCallId);
        if (toolCall is null)
            return null;

        var memberName = await _readModel.Query<Member>().Where(m => m.Id == toolCall.MemberId).Select(m => m.Name).FirstOrDefaultAsync();

        return new ToolCallDto(
            toolCall.Id.Value,
            toolCall.AgentRunId?.Value,
            toolCall.MemberId.Value,
            memberName ?? string.Empty,
            toolCall.Tool.InstallationId.Value,
            toolCall.Tool.MethodKey,
            PlanStepMapper.ResolvedArgumentsJson(toolCall.Arguments),
            toolCall.Status.ToString(),
            toolCall.ResultJson,
            toolCall.FailureReason,
            toolCall.CreatedAt,
            toolCall.EndedAt);
    }
}
