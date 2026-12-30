using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Application.Queries;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.Groups;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRuns;

// the newest first; steps are counted in sql
internal class GetAgentRunsQueryHandler : IQueryHandler<GetAgentRunsQuery, AgentRunsPage>
{
    private readonly IReadModel _readModel;

    public GetAgentRunsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<AgentRunsPage> HandleAsync(GetAgentRunsQuery query)
    {
        var limit = Math.Clamp(query.Limit, 1, 200);
        var ids = query.Ids.Select(id => new AgentRunId(id)).ToList();

        var runs = _readModel.Query<AgentRun>().Where(r => ids.Contains(r.Id));
        if (query.GroupId is { } group)
        {
            var groupId = new GroupId(group);
            runs = runs.Where(r => r.GroupId == groupId);
        }

        if (PageCursor.Parse(query.Cursor) is var (time, id))
        {
            var runId = new AgentRunId(id);
            runs = runs.Where(r => r.StartedAt < time || (r.StartedAt == time && r.Id.CompareTo(runId) < 0));
        }

        var rows = await runs
            .OrderByDescending(r => r.StartedAt)
            .ThenByDescending(r => r.Id)
            .Take(limit + 1)
            .Select(r => new
            {
                r.Id,
                r.GroupId,
                r.AuthorId,
                r.MessageId,
                r.Status,
                r.FailureReason,
                r.StartedAt,
                r.EndedAt,
                StepCount = r.Plan == null ? 0 : r.Plan.Steps.Count()
            })
            .ToListAsync();

        var page = rows.Take(limit).ToList();
        var nextCursor = rows.Count > limit ? new PageCursor(page[^1].StartedAt, page[^1].Id.Value).ToString() : null;

        // the prompt is the text of the message that started the run
        var messageIds = page.Select(r => r.MessageId).ToList();
        var prompts = await _readModel.Query<GroupMessage>()
            .Where(m => messageIds.Contains(m.Id))
            .Select(m => new { m.Id, m.Content })
            .ToListAsync();
        var texts = prompts.ToDictionary(m => m.Id.Value, m => m.Content is TextContent text ? text.Text : string.Empty);

        return new AgentRunsPage(
            page.Select(r => new AgentRunSummaryDto(r.Id.Value, r.GroupId.Value, r.AuthorId.Value, texts.GetValueOrDefault(r.MessageId.Value, string.Empty),
                r.Status.ToString(), r.FailureReason, r.StartedAt, r.EndedAt, r.StepCount)).ToList(),
            nextCursor);
    }
}
