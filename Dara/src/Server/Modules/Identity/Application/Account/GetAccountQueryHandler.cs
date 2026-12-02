using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Identity.Application.Account;

public class GetAccountQueryHandler : IQueryHandler<GetAccountQuery, AccountDto?>
{
    private readonly IReadModel _readModel;

    public GetAccountQueryHandler(IReadModel readModel)
    {
        _readModel = readModel;
    }

    public async Task<AccountDto?> HandleAsync(GetAccountQuery query)
    {
        var userId = new UserId(query.UserId);
        var user = await _readModel.Query<User>().FirstOrDefaultAsync(u => u.Id == userId);
        return user == null ? null : new AccountDto(user.Id.Value, user.Login, user.Email);
    }
}
