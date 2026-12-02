using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.GetUser;

public class GetAllUsersQueryHandler : IQueryHandler<GetAllUsersQuery,List<(Guid userId, string login)>>
{
    private readonly IReadModel _readModel;

    public GetAllUsersQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public Task<List<(Guid userId, string login)>> HandleAsync(GetAllUsersQuery query)
    {
        var users = _readModel.Query<User>().ToList().Select(e => (
            e.Id.Value,
            e.Login
        )).ToList();

        return Task.FromResult(users);
    }
}
