using System.Globalization;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.AgentRuns.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Contents;
using Dara.Modules.Groups.Domain.Groups;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.AgentRuns.Queries.GetAgentRuns;

// the newest first; the cursor is the start time and the id of the last run of the page before; steps are counted in sql
public class GetAgentRunsQueryHandler : IQueryHandler<GetAgentRunsQuery, AgentRunsPage>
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

        // typed ids cannot be compared or ordered in sql, so the page starts at the time of the cursor and skips up to its run
        var cursor = ParseCursor(query.Cursor);
        if (cursor is { } c)
            runs = runs.Where(r => r.StartedAt <= c.StartedAt);

        var rows = await runs
            .OrderByDescending(r => r.StartedAt)
            .Take(limit + 2)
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
        if (cursor is { } after)
            rows = rows.SkipWhile(r => r.StartedAt == after.StartedAt && r.Id.Value != after.Id).SkipWhile(r => r.Id.Value == after.Id).ToList();

        var page = rows.Take(limit).ToList();
        var nextCursor = rows.Count > limit ? ToCursor(page[^1].StartedAt, page[^1].Id.Value) : null;

        // the prompt is the text of the message that started the run
        var messageIds = page.Select(r => r.MessageId).ToList();
        var prompts = await _readModel.Query<GroupMessage>()
            .Where(m => messageIds.Contains(m.Id))
            .Select(m => new { m.Id, m.Content })
            .ToListAsync();
        var texts = prompts.ToDictionary(m => m.Id.Value, m => m.Content is TextContent text ? text.Text : string.Empty);

        return new AgentRunsPage(
            page.Select(r => new AgentRunSummaryDto(r.Id.Value, r.GroupId.Value, r.AuthorId.Value, texts.GetValueOrDefault(r.MessageId.Value, string.Empty),
                r.Status.Value, r.FailureReason, r.StartedAt, r.EndedAt, r.StepCount)).ToList(),
            nextCursor);
    }

    // a cursor that does not parse starts from the newest run
    private static (DateTime StartedAt, Guid Id)? ParseCursor(string? cursor)
    {
        var parts = cursor?.Split('_');
        if (parts is not [var ticks, var id]
            || !long.TryParse(ticks, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            || value > DateTime.MaxValue.Ticks
            || !Guid.TryParse(id, out var runId))
            return null;

        return (new DateTime(value, DateTimeKind.Utc), runId);
    }

    private static string ToCursor(DateTime startedAt, Guid id)
    {
        return $"{startedAt.Ticks.ToString(CultureInfo.InvariantCulture)}_{id:N}";
    }
}
