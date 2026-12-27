using Dara.BuildingBlocks.Application.DataAccess;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Application.Groups;

public static class GroupReadModelExtensions
{
    // the members of the group now, null when the group was deleted
    public static async Task<IReadOnlyList<MemberId>?> FindMemberIdsAsync(this IReadModel readModel, GroupId groupId)
    {
        return await readModel.Query<Group>()
            .Where(g => g.Id == groupId && g.DeletedAt == null)
            .Select(g => g.MemberIds)
            .SingleOrDefaultAsync();
    }
}
