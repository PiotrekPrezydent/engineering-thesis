using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Identity.Application.AccessControl;

namespace Dara.Api.Authorization;

// the permission a route needs, next to the route: .RequirePermission(GroupsAuth.Group, GroupsAuth.Permissions.RenameGroup, "groupId")
public static class RequirePermissionExtensions
{
    // the object is the value of the route parameter routeValue
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, ResourceType resource, PermissionName permission, string routeValue)
        where TBuilder : IEndpointConventionBuilder
    {
        return builder.AddEndpointFilter(new RequirePermissionEndpointFilter(resource, permission, routeValue));
    }

    // the object is the account of the acting client: routes of the account have no id in the route
    // (/account/email, /account/password, /clients/registration-codes)
    public static TBuilder RequireAccountPermission<TBuilder>(this TBuilder builder, PermissionName permission)
        where TBuilder : IEndpointConventionBuilder
    {
        return builder.AddEndpointFilter(new RequirePermissionEndpointFilter(IdentityAuth.User, permission, null));
    }
}
