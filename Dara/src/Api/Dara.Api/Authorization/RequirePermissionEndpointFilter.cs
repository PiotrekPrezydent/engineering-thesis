using Dara.BuildingBlocks.Infrastructure.AccessControl;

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

        // the route takes only a guid there ({id:guid}), any other text is 404 before this filter
        var objectId = RouteValue is null ? acting!.UserId : Guid.Parse(httpContext.Request.RouteValues[RouteValue]!.ToString()!);

        var checker = httpContext.RequestServices.GetRequiredService<PermissionChecker>();
        var problem = await checker.CheckAsync(acting!, ResourceType, PermissionName, objectId, httpContext.RequestAborted);

        return problem ?? await next(context);
    }
}
