using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Application.Groups.Queries.Dtos;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.Groups.Queries.GetGroup;

// members with their kind, tools and connection, the join code only for the owner
public class GetGroupQueryHandler : IQueryHandler<GetGroupQuery, GroupDto?>
{
    private readonly IReadModel _readModel;
    private readonly IClientConnections _connections;

    public GetGroupQueryHandler(IReadModel readModel, IClientConnections connections)
    {
        _readModel = readModel;
        _connections = connections;
    }

    public async Task<GroupDto?> HandleAsync(GetGroupQuery query)
    {
        var groupId = new GroupId(query.GroupId);
        var group = await _readModel.Query<Group>().SingleOrDefaultAsync(g => g.Id == groupId && g.DeletedAt == null);
        if (group is null)
            return null;

        // typed ids: a relational provider cannot read .Value of a converted id in sql
        var memberIds = group.MemberIds.ToList();
        var members = await _readModel.Query<Member>()
            .Include(m => m.Installations)
            .Where(m => memberIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id.Value);

        var memberDtos = group.MemberIds
            .Select(id => ToDto(id, members.GetValueOrDefault(id.Value), group.OwnerId))
            .OrderByDescending(m => m.IsOwner)
            .ThenBy(m => m.Name)
            .ToList();
        var isOwner = group.OwnerId.Match(query.MemberId);
        var ownerName = members.GetValueOrDefault(group.OwnerId.Value)?.Name ?? "";

        return new GroupDto(
            group.Id.Value,
            group.Name,
            group.OwnerId.Value,
            ownerName,
            isOwner,
            isOwner ? group.JoinCode.Value : null,
            isOwner ? group.JoinCode.ExpiresAt : null,
            group.AgentConfigurationId?.Value,
            group.CreatedAt,
            memberDtos);
    }

    // a member not yet registered has no name and no tools
    private GroupMemberDto ToDto(MemberId id, Member? member, MemberId ownerId)
    {
        return new GroupMemberDto(
            id.Value,
            member?.Name ?? "",
            (member?.Kind ?? ClientKind.Basic).ToString(),
            member?.IsRevoked ?? false,
            id == ownerId,
            member?.Installations.Sum(i => i.Tools.Count) ?? 0,
            _connections.IsConnected(id.Value));
    }
}
