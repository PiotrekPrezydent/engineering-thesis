using Dara.Contracts.Identity.Responses;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;

namespace Dara.Api.Modules.Identity.Mapping;

public static class AccountResponses
{
    public static AccountResponse ToResponse(this AccountDto account)
    {
        return new AccountResponse(account.UserId, account.Login, account.Email);
    }
}
