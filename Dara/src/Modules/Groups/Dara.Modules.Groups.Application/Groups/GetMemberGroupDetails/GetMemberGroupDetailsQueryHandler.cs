using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Groups.Rules;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.Groups.GetMemberGroupDetails;

public class GetMemberGroupDetailsQueryHandler : IQueryHandler<GetMemberGroupDetailsQuery, MemberGroupDetailsDto>
{
    private readonly IReadModel _readModel;

    public GetMemberGroupDetailsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<MemberGroupDetailsDto> HandleAsync(GetMemberGroupDetailsQuery query)
    {
        var group = await _readModel.Query<Group>()
            .Include(g => g.Members)
            .FirstOrDefaultAsync(e => e.Id.Match(query.GroupId)) ?? throw new EntityNotFoundException("Group", query.GroupId);

        var rule = new OnlyActualGroupMemberCanReadGroupRule(group.Members, new MemberId(query.MemberId));
        if (rule.IsBroken())
            throw new BusinessRuleValidationException(rule);

        // typed ids: a relational provider cannot read .Value of a converted id in sql
        var memberIds = group.Members.Select(m => m.MemberId).ToList();
        var mirror = await _readModel.Query<Member>()
            .Where(m => memberIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id.Value);

        var members = group.Members
            .Select(m => new GroupMemberDto(m.MemberId.Value, mirror.GetValueOrDefault(m.MemberId.Value)?.Name ?? "",
                mirror.GetValueOrDefault(m.MemberId.Value)?.IsRevoked ?? false, group.CreatorId == m.MemberId))
            .OrderByDescending(m => m.IsOwner).ThenBy(m => m.Name)
            .ToList();
        var isOwner = group.CreatorId.Match(query.MemberId);
        var ownerName = mirror.GetValueOrDefault(group.CreatorId.Value)?.Name ?? "";

        return new MemberGroupDetailsDto(group.Id.Value, group.Name, group.CreatorId.Value, ownerName, isOwner, isOwner ? group.JoinCode : null, members);
    }
}
