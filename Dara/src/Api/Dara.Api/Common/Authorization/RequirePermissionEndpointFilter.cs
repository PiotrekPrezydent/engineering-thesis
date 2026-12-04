using Dara.BuildingBlocks.Application.Authorization;
using Dara.Modules.Authorization.Application;
using Dara.Contracts.Authorization;

namespace Dara.Api.Common.Authorization;

// before the handler: the id of the entity from the route (400 when it is no guid), then the permission of the
// caller on that entity (403 when no relation and no additional role gives it)
public sealed class RequirePermissionEndpointFilter : IEndpointFilter
{
    private readonly IAccessPermission _permission;
    private readonly string _objectIdRouteValue;

    public RequirePermissionEndpointFilter(IAccessPermission permission, string objectIdRouteValue)
    {
        _permission = permission;
        _objectIdRouteValue = objectIdRouteValue;
    }

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!Guid.TryParse(http.Request.RouteValues[_objectIdRouteValue]?.ToString(), out var objectId))
            return AuthorizationProblems.Problem(StatusCodes.Status400BadRequest, AuthorizationErrorCodes.InvalidObjectId,
                $"route value {_objectIdRouteValue} is not the id of an entity");

        var authorization = http.RequestServices.GetRequiredService<IAuthorizationModule>();
        if (!await PermissionGate.IsAllowedAsync(http.User, authorization, _permission, objectId))
            return AuthorizationProblems.Forbidden($"the caller may not {_permission.Value} on this entity");

        return await next(context);
    }
}

public static class RequirePermissionExtensions
{
    // app.MapPost("/groups/{groupId}/messages", ...).RequirePermission(GroupPermission.SendMessage, "groupId");
    // an endpoint that needs several permissions gets several marks, each is checked in order
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, IAccessPermission permission, string objectIdRouteValue)
        where TBuilder : IEndpointConventionBuilder
    {
        return builder.AddEndpointFilter(new RequirePermissionEndpointFilter(permission, objectIdRouteValue));
    }
}
