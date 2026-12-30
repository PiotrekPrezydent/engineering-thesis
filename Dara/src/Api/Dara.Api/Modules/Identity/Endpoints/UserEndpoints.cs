using Dara.Api.Authorization;
using Dara.Api.Hubs.Connections;
using Dara.Api.Modules.Identity.Mapping;
using Dara.Api.Problems;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access.Queries.LookupResources;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.AccessControl;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;
using Dara.Modules.Identity.Application.Users.Queries.GetUser;
using Dara.Modules.Identity.Application.Users.Queries.GetUsers;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Modules.Identity.Endpoints;

// the accounts the acting client may see (its own and those that gave it a relation); only a view, a change of another
// account goes through the ordinary routes with X-Act-As
public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var users = app.MapGroup(UserRoutes.Prefix);

        users.MapGet("", GetUsersAsync);
        users.MapGet(UserRoutes.UserTemplate, GetUserAsync)
            .RequirePermission(IdentityAuth.User, IdentityAuth.Permissions.GetUser, "userId");

        return app;
    }

    // a new relation shows up here a moment after it is written: a list is asked once, without the second check
    private static async Task<Ok<ListResponse<UserSummaryResponse>>> GetUsersAsync(ActingClient acting, IAuthorizationModule authorization,
        IIdentityModule identity)
    {
        var ids = await authorization.ExecuteQueryAsync<LookupResourcesQuery, IReadOnlyList<Guid>>(
            new LookupResourcesQuery(acting.ClientId, IdentityAuth.User, IdentityAuth.Permissions.GetUser));
        var users = await identity.ExecuteQueryAsync<GetUsersQuery, List<UserSummaryDto>>(new GetUsersQuery(ids));

        return TypedResults.Ok(new ListResponse<UserSummaryResponse>(users.Select(u => u.ToResponse()).ToList()));
    }

    // the account with its clients that are not revoked
    private static async Task<Results<Ok<UserResponse>, ProblemHttpResult>> GetUserAsync(Guid userId, IIdentityModule identity,
        ClientConnections connections)
    {
        var user = await identity.ExecuteQueryAsync<GetUserQuery, UserDto?>(new GetUserQuery(userId));
        if (user is null)
            return ApiProblems.NotFound();

        return TypedResults.Ok(user.ToResponse(connections));
    }
}
