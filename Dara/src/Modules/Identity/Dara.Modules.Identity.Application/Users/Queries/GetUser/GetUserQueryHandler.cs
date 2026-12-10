using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Application.Users.Queries.GetUser;

public class GetUserQueryHandler : IQueryHandler<GetUserQuery, UserDto?>
{
    private readonly IReadModel _readModel;

    public GetUserQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<UserDto?> HandleAsync(GetUserQuery query)
    {
        var userId = new UserId(query.UserId);
        var login = await _readModel.Query<User>().Where(u => u.Id == userId).Select(u => u.Login).FirstOrDefaultAsync();
        if (login == null)
            return null;

        // get_user on the account gives get_client on each of its clients, so no filter per client
        var clients = await _readModel.Query<Client>()
            .Where(c => c.UserId == userId && c.RevokedAt == null)
            .OrderBy(c => c.RegisteredAt)
            .ThenBy(c => c.Name)
            .ToListAsync();

        return new UserDto(query.UserId, login, clients.Single(c => c.IsMain).Id.Value, clients.Select(c => c.ToDto()).ToList());
    }
}
