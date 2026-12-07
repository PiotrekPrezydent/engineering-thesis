using Dara.Api.Modules.Contracts;
using Dara.Modules.Authorization.Application;

#pragma warning disable CS1998 // the handlers stay empty until the module answers

namespace Dara.Api.Modules.Authorization;

// the access schema, the relations of the caller, granting and revoking a relation and the check of a permission
public static class AuthorizationEndpoints
{
    public static IEndpointRouteBuilder MapAuthorizationEndpoints(this IEndpointRouteBuilder app)
    {
        var authorization = app.MapGroup("/authorization").RequireAuthorization();

        authorization.MapGet("/schema", GetSchemaAsync);
        authorization.MapGet("/me/relations", ListMyRelationsAsync);
        authorization.MapPost("/relations", GrantRelationAsync);
        authorization.MapDelete("/relations", RevokeRelationAsync);
        authorization.MapGet("/check", CheckAsync);

        return app;
    }

    private static async Task<IResult> GetSchemaAsync(IAuthorizationModule module, Guid clientId, [AsParameters] GetAuthorizationSchemaRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> ListMyRelationsAsync(IAuthorizationModule module, Guid clientId, [AsParameters] ListMyRelationsRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> GrantRelationAsync(IAuthorizationModule module, Guid clientId, GrantRelationRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> RevokeRelationAsync(IAuthorizationModule module, Guid clientId, [AsParameters] RevokeRelationRequest request)
    {
        return TypedResults.Ok();
    }

    private static async Task<IResult> CheckAsync(IAuthorizationModule module, Guid clientId, [AsParameters] CheckAccessRequest request)
    {
        return TypedResults.Ok();
    }
}
