using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentRuns.Mapping;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRun;

// the plan with what the tool calls did, the answer of the run, the frozen tools and the configuration without the key
internal class GetAgentRunQueryHandler : IQueryHandler<GetAgentRunQuery, AgentRunDto?>
{
    private readonly IReadModel _readModel;

    public GetAgentRunQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<AgentRunDto?> HandleAsync(GetAgentRunQuery query)
    {
        var runId = new AgentRunId(query.AgentRunId);
        var agentRun = await _readModel.Query<AgentRun>()
            .Include(r => r.Plan)
            .ThenInclude(p => p!.Steps)
            .FirstOrDefaultAsync(r => r.Id == runId);

        if (agentRun is null)
            return null;

        var content = await _readModel.Query<GroupMessage>().Where(m => m.Id == agentRun.MessageId).Select(m => m.Content).SingleOrDefaultAsync();
        var calls = await _readModel.Query<MemberToolCall>()
            .Where(c => c.AgentRunId == runId)
            .ToDictionaryAsync(c => c.Id.Value);

        // a name is compared with the group of now too: a device that was not connected at the start is in the list of members
        var readerId = new MemberId(query.ReaderId);
        var group = await _readModel.Query<Group>().SingleAsync(g => g.Id == agentRun.GroupId);
        var frozen = agentRun.Group.Members.Select(m => (Id: m.MemberId, m.Name)).ToList();
        var memberIds = group.MemberIds.Concat(frozen.Select(m => m.Id)).Append(readerId).Distinct().ToList();
        var members = await _readModel.Query<Member>().Where(m => memberIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
        var names = new MemberNames(frozen.Concat(members.Values.Select(m => (m.Id, m.Name))));
        var mine = members.Values.Where(m => m.UserId is not null && m.UserId == members.GetValueOrDefault(readerId)?.UserId)
            .Select(m => m.Id)
            .ToHashSet();

        var configuration = agentRun.Configuration;
        return new AgentRunDto(
            agentRun.Id.Value,
            agentRun.GroupId.Value,
            agentRun.AuthorId.Value,
            agentRun.MessageId.Value,
            content is TextContent text ? text.Text : string.Empty,
            agentRun.Status.ToString(),
            agentRun.FailureReason,
            configuration.ConfigurationId.Value,
            configuration.ProviderName,
            configuration.ModelName,
            agentRun.TokenUsage.InputTokens,
            agentRun.TokenUsage.OutputTokens,
            agentRun.StartedAt,
            agentRun.EndedAt,
            agentRun.ParticipantIds.Select(id => id.Value).ToList(),
            agentRun.Group.Members
                .SelectMany(m => m.Tools.Select(t => new RunToolDto(t.ToolId.InstallationId.Value, t.ToolId.MethodKey, m.MemberId.Value,
                    names.Shown(m.MemberId, m.Name), t.Description)))
                .ToList(),
            agentRun.Plan?.Steps.OrderBy(s => s.Number).Select(s => ToDto(agentRun, s, calls.GetValueOrDefault(s.ToolCallId.Value), names, mine))
                .ToList() ?? [],
            agentRun.Plan?.AnswerTemplate,
            AgentRunAnswer.Of(agentRun, calls));
    }

    // a step without a call was not requested yet, or a value filled from results did not fit
    private static PlanStepDto ToDto(AgentRun agentRun, PlanStep step, MemberToolCall? call, MemberNames names,
        IReadOnlySet<MemberId> mine)
    {
        var (executor, tool) = PlanStepMapper.ToolOf(agentRun, step);
        return new PlanStepDto(
            step.ToolCallId.Value,
            step.Number,
            executor.MemberId.Value,
            names.Shown(executor.MemberId, executor.Name),
            mine.Contains(executor.MemberId),
            tool.ToolId.InstallationId.Value,
            tool.ToolId.MethodKey,
            PlanStepMapper.ArgumentsJson(step.Call),
            step.Status.ToString(),
            call is null ? null : PlanStepMapper.ResolvedArgumentsJson(call.Arguments),
            call?.ResultJson,
            call?.FailureReason);
    }
}
