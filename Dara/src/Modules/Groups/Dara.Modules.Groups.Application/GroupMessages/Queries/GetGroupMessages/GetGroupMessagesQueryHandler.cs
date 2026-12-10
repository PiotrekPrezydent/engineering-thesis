using System.Globalization;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.GroupMessages.Queries.GetGroupMessages;

// the newest first; the cursor is the time and the id of the last message of the page before
public class GetGroupMessagesQueryHandler : IQueryHandler<GetGroupMessagesQuery, GroupMessagesPage>
{
    private readonly IReadModel _readModel;

    public GetGroupMessagesQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<GroupMessagesPage> HandleAsync(GetGroupMessagesQuery query)
    {
        var limit = Math.Clamp(query.Limit, 1, 200);
        var groupId = new GroupId(query.GroupId);

        var messages = _readModel.Query<GroupMessage>().Where(m => m.GroupId == groupId);
        if (query.Channel is { } channel)
            messages = messages.Where(m => m.Channel == channel);

        // typed ids cannot be compared or ordered in sql, so the page starts at the time of the cursor and skips up to its message; two
        // messages with the same time are only possible within one tick
        var cursor = ParseCursor(query.Cursor);
        if (cursor is { } c)
            messages = messages.Where(m => m.SentAt <= c.SentAt);

        var rows = await messages
            .OrderByDescending(m => m.SentAt)
            .Take(limit + 2)
            .ToListAsync();
        if (cursor is { } after)
            rows = rows.SkipWhile(m => m.SentAt == after.SentAt && m.Id.Value != after.Id).SkipWhile(m => m.Id.Value == after.Id).ToList();

        var page = rows.Take(limit).ToList();
        var nextCursor = rows.Count > limit ? ToCursor(page[^1]) : null;

        return new GroupMessagesPage(await ToDtosAsync(page), nextCursor);
    }

    private async Task<List<GroupMessageDto>> ToDtosAsync(List<GroupMessage> messages)
    {
        // typed ids: a relational provider cannot read .Value of a converted id in sql
        var authorIds = messages.Select(m => m.Author).OfType<MemberAuthor>().Select(a => a.MemberId).Distinct().ToList();
        var names = await _readModel.Query<Member>()
            .Where(m => authorIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id.Value, m => m.Name);

        var messageIds = messages.Where(m => m.Channel == MessageChannel.Agent).Select(m => m.Id).ToList();
        var runs = await _readModel.Query<AgentRun>()
            .Where(r => messageIds.Contains(r.MessageId))
            .Select(r => new { r.MessageId, r.Id })
            .ToDictionaryAsync(r => r.MessageId.Value, r => r.Id.Value);

        return messages
            .Select(m => new GroupMessageDto(
                m.Id.Value,
                m.Channel.ToString(),
                MessageAuthorDto.From(m.Author, m.Author is MemberAuthor a ? names.GetValueOrDefault(a.MemberId.Value) : null),
                MessageContentDto.From(m.Content),
                m.SentAt,
                runs.TryGetValue(m.Id.Value, out var runId) ? runId : null))
            .ToList();
    }

    // a cursor that does not parse starts from the newest message
    private static (DateTime SentAt, Guid Id)? ParseCursor(string? cursor)
    {
        var parts = cursor?.Split('_');
        if (parts is not [var ticks, var id]
            || !long.TryParse(ticks, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            || value > DateTime.MaxValue.Ticks
            || !Guid.TryParse(id, out var messageId))
            return null;

        return (new DateTime(value, DateTimeKind.Utc), messageId);
    }

    private static string ToCursor(GroupMessage message)
    {
        return $"{message.SentAt.Ticks.ToString(CultureInfo.InvariantCulture)}_{message.Id.Value:N}";
    }
}
