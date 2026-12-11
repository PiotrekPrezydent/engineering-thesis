using Dara.Api.Problems;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Contracts.Errors;

namespace Dara.Api.Authorization;

// checks one permission on one object before the endpoint runs: the object is the route value RouteValue, or the
// account of the acting client when RouteValue is null (routes of the account without an id); a refusal ends the
// request with the problem of PermissionChecker
public sealed class RequirePermissionEndpointFilter : IEndpointFilter
{
    public ResourceType ResourceType { get; }
    public PermissionName PermissionName { get; }
    public string? RouteValue { get; }

    public RequirePermissionEndpointFilter(ResourceType resourceType, PermissionName permissionName, string? routeValue)
    {
        ResourceType = resourceType;
        PermissionName = permissionName;
        RouteValue = routeValue;
    }

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        var acting = await ActingClient.BindAsync(httpContext);

        Guid objectId;
        if (RouteValue is null)
            objectId = acting!.UserId;
        else if (!Guid.TryParse(httpContext.Request.RouteValues[RouteValue]?.ToString(), out objectId))
            return ApiProblems.BadRequest(CommonErrorCodes.InvalidObjectId, $"the route value '{RouteValue}' is not an id");

        var checker = httpContext.RequestServices.GetRequiredService<PermissionChecker>();
        var problem = await checker.CheckAsync(acting!, ResourceType, PermissionName, objectId, httpContext.RequestAborted);

        return problem ?? await next(context);
    }
}
