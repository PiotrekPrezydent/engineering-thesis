using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Groups.Domain.GroupMessages;
using Dara.Server.Modules.Groups.Domain.Groups;
using Dara.Server.Modules.Groups.Domain.Groups.Rules;
using Dara.Server.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Groups.Application.Messages.GetGroupMessages;

public class GetGroupMessagesQueryHandler : IQueryHandler<GetGroupMessagesQuery, List<GroupMessageDto>>
{
    private readonly IReadModel _readModel;
    private readonly IGroupMessageRepository _messages;

    public GetGroupMessagesQueryHandler(IReadModel readModel, IGroupMessageRepository messages)
    {
        _readModel = readModel;
        _messages = messages;
    }

    public async Task<List<GroupMessageDto>> HandleAsync(GetGroupMessagesQuery query)
    {
        var group = await _readModel.Query<Group>()
            .Include(g => g.Members)
            .FirstOrDefaultAsync(e => e.Id.Match(query.GroupId)) ?? throw new EntityNotFoundException("Group", query.GroupId);

        var rule = new OnlyActualGroupMemberCanReadGroupRule(group.Members, new MemberId(query.MemberId));
        if (rule.IsBroken())
            throw new BuisnessRuleValidationException(rule);

        var messages = await _messages.GetLatestAsync(group.Id, Math.Clamp(query.Count, 1, 200));
        var authorIds = messages.Select(m => m.AuthorId.Value).Distinct().ToList();
        var names = await _readModel.Query<Member>()
            .Where(m => authorIds.Contains(m.Id.Value))
            .ToDictionaryAsync(m => m.Id.Value, m => m.Name);

        return messages
            .Select(m => new GroupMessageDto(m.Id.Value, m.AuthorId.Value, names.GetValueOrDefault(m.AuthorId.Value, ""), m.Content, m.SentAt))
            .ToList();
    }
}
