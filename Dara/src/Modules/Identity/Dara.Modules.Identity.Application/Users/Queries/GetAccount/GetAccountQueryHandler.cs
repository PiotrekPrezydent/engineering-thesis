using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Queries;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;
using Dara.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Application.Users.Queries.GetAccount;

internal class GetAccountQueryHandler : IQueryHandler<GetAccountQuery, AccountDto?>
{
    private readonly IReadModel _readModel;

    public GetAccountQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<AccountDto?> HandleAsync(GetAccountQuery query)
    {
        var userId = new UserId(query.UserId);
        // without the hash of the password and the codes
        var user = await _readModel.Query<User>()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.Login, u.Email })
            .FirstOrDefaultAsync();
        return user == null ? null : new AccountDto(user.Id.Value, user.Login, user.Email);
    }
}
