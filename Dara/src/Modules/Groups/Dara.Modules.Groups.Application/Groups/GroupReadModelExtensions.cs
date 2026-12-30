using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.Groups;

public static class GroupReadModelExtensions
{
    // the members that can do something in the group now, null when the group was deleted; a revoked client is in the group
    // only as history
    public static async Task<IReadOnlyList<MemberId>?> FindActiveMemberIdsAsync(this IReadModel readModel, GroupId groupId)
    {
        var memberIds = await readModel.Query<Group>()
            .Where(g => g.Id == groupId && g.DeletedAt == null)
            .Select(g => g.MemberIds)
            .SingleOrDefaultAsync();
        if (memberIds is null)
            return null;

        var revokedIds = await readModel.Query<Member>()
            .Where(m => memberIds.Contains(m.Id) && m.IsRevoked)
            .Select(m => m.Id)
            .ToListAsync();
        return memberIds.Except(revokedIds).ToList();
    }
}
