using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.Groups.Queries.GetMemberGroups;

internal class GetMemberGroupsQueryHandler : IQueryHandler<GetMemberGroupsQuery, List<MemberGroupDto>>
{
    private readonly IReadModel _readModel;

    public GetMemberGroupsQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<MemberGroupDto>> HandleAsync(GetMemberGroupsQuery query)
    {
        var memberId = new MemberId(query.MemberId);
        var groups = await _readModel.Query<Group>()
            .Where(g => g.MemberIds.Contains(memberId) && g.DeletedAt == null)
            .OrderBy(g => g.Name)
            .ToListAsync();

        // typed ids: a relational provider cannot read .Value of a converted id in sql
        var ownerIds = groups.Select(g => g.OwnerId).Distinct().ToList();
        var owners = await _readModel.Query<Member>()
            .Where(m => ownerIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id.Value, m => m.Name);

        // a revoked client stays in its groups as history, so it does not count
        var memberIds = groups.SelectMany(g => g.MemberIds).Distinct().ToList();
        var revokedIds = (await _readModel.Query<Member>()
            .Where(m => memberIds.Contains(m.Id) && m.IsRevoked)
            .Select(m => m.Id)
            .ToListAsync()).ToHashSet();

        return groups
            .Select(g => new MemberGroupDto(g.Id.Value, g.Name, g.OwnerId.Value, owners.GetValueOrDefault(g.OwnerId.Value, ""),
                g.OwnerId == memberId, g.MemberIds.Count(id => !revokedIds.Contains(id))))
            .ToList();
    }
}
