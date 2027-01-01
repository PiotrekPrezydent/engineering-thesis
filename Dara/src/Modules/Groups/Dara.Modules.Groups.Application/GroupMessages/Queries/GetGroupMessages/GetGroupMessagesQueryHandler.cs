using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.GroupMessages.Queries.Dtos;
using Dara.Modules.Groups.Application.Members;
using Dara.Modules.Groups.Application.Queries;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.GroupMessages.Authors;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.GroupMessages.Queries.GetGroupMessages;

// the newest first
internal class GetGroupMessagesQueryHandler : IQueryHandler<GetGroupMessagesQuery, GroupMessagesPage>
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
        if (query.Channel is not null)
        {
            var channel = MessageChannelText.Parse(query.Channel);
            messages = messages.Where(m => m.Channel == channel);
        }

        if (PageCursor.Parse(query.Cursor) is var (time, id))
        {
            var messageId = new GroupMessageId(id);
            messages = messages.Where(m => m.SentAt < time || (m.SentAt == time && m.Id.CompareTo(messageId) < 0));
        }

        var rows = await messages
            .OrderByDescending(m => m.SentAt)
            .ThenByDescending(m => m.Id)
            .Take(limit + 1)
            .ToListAsync();

        var page = rows.Take(limit).ToList();
        var nextCursor = rows.Count > limit ? new PageCursor(page[^1].SentAt, page[^1].Id.Value).ToString() : null;

        return new GroupMessagesPage(await ToDtosAsync(groupId, page), nextCursor);
    }

    private async Task<List<GroupMessageDto>> ToDtosAsync(GroupId groupId, List<GroupMessage> messages)
    {
        // the members too, so an author has the name the list of members shows
        var group = await _readModel.Query<Group>().SingleOrDefaultAsync(g => g.Id == groupId);
        var authorIds = messages.Select(m => m.Author).OfType<MemberAuthor>().Select(a => a.MemberId);

        // typed ids: a relational provider cannot read .Value of a converted id in sql
        var knownIds = authorIds.Concat(group?.MemberIds ?? []).Distinct().ToList();
        var members = await _readModel.Query<Member>()
            .Where(m => knownIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.Name);
        var names = new MemberNames(members.Select(m => (m.Key, m.Value)));

        var messageIds = messages.Where(m => m.Channel == MessageChannel.Agent).Select(m => m.Id).ToList();
        var runs = await _readModel.Query<AgentRun>()
            .Where(r => messageIds.Contains(r.MessageId))
            .Select(r => new { r.MessageId, r.Id })
            .ToDictionaryAsync(r => r.MessageId.Value, r => r.Id.Value);

        return messages
            .Select(m => new GroupMessageDto(
                m.Id.Value,
                m.Channel.ToString(),
                MessageAuthorDto.From(m.Author, m.Author is MemberAuthor a ? names.Shown(a.MemberId, members.GetValueOrDefault(a.MemberId) ?? "") : null),
                MessageContentDto.From(m.Content),
                m.SentAt,
                runs.TryGetValue(m.Id.Value, out var runId) ? runId : null))
            .ToList();
    }
}
