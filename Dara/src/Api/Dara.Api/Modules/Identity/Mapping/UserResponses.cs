using Dara.Api.Hubs.Connections;
using Dara.Contracts.Identity.Responses;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;

namespace Dara.Api.Modules.Identity.Mapping;

public static class UserResponses
{
    // a position of the list of accounts
    public static UserSummaryResponse ToResponse(this UserSummaryDto user)
    {
        return new UserSummaryResponse(user.UserId, user.Login);
    }

    // the view of one account with its clients
    public static UserResponse ToResponse(this UserDto user, ClientConnections connections)
    {
        return new UserResponse(user.UserId, user.Login, user.MainClientId, user.Clients.Select(c => c.ToResponse(connections)).ToList());
    }
}
