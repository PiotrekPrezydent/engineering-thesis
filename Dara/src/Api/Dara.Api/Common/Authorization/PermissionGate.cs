using System.Security.Claims;
using Dara.Api.Common.Authentication;
using Dara.BuildingBlocks.Application.Authorization;
using Dara.Modules.Authorization.Application;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Application.Access.IsAuthorized;

namespace Dara.Api.Common.Authorization;

internal static class PermissionGate
{
    // default deny; the caller is always a client: a hub client by its token, the panel client by the panel cookie
    // (ADR-0035); the host asks Authorization nothing but IsAuthorized(caller, permission, entity)
    public static async Task<bool> IsAllowedAsync(ClaimsPrincipal user, IAuthorizationModule authorization, IAccessPermission permission, Guid objectId)
    {
        if (!user.IsClient() && !user.IsAccount())
            return false;

        return await authorization.ExecuteQueryAsync<IsAuthorizedQuery, bool>(new IsAuthorizedQuery(user.SenderId(), permission.Value, EntityIds.Of(objectId)));
    }
}
