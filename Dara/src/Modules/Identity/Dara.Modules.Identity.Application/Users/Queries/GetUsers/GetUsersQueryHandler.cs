using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;
using Dara.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Application.Users.Queries.GetUsers;

public class GetUsersQueryHandler : IQueryHandler<GetUsersQuery, List<UserSummaryDto>>
{
    private readonly IReadModel _readModel;

    public GetUsersQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<List<UserSummaryDto>> HandleAsync(GetUsersQuery query)
    {
        var userIds = query.Ids.Select(id => new UserId(id)).ToList();
        var users = await _readModel.Query<User>()
            .Where(u => userIds.Contains(u.Id))
            .OrderBy(u => u.Login)
            .Select(u => new { u.Id, u.Login })
            .ToListAsync();

        return users.Select(u => new UserSummaryDto(u.Id.Value, u.Login)).ToList();
    }
}
