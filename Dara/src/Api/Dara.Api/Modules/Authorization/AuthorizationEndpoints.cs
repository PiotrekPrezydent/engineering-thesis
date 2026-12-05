using System.Security.Claims;
using Dara.Api.Common.Authentication;
using Dara.Api.Common.Authorization;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access.CheckAccess;
using Dara.Modules.Authorization.Application.Access.GetSchema;
using Dara.Modules.Authorization.Application.RelationTuples.GetMyRelations;
using Dara.Modules.Authorization.Application.RelationTuples.GrantRelation;
using Dara.Modules.Authorization.Application.RelationTuples.RevokeRelation;
using Dara.Contracts.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dara.Api.Modules.Authorization;

// anyone with a session calls them, a client by its token or the panel client by the panel cookie, as itself (the
// caller); a relation a module marks Grantable is granted and revoked by a caller with manage_access on the object or
// by the administrator of the server, checked by the rules of Authorization (403); check tells whether the caller
// holds a permission on an entity and through which tuples
public static class AuthorizationEndpoints
{
    public static IEndpointRouteBuilder MapAuthorizationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(AuthorizationRoutes.Group)
            .RequireAuthorization()
            .AddEndpointFilter<AuthorizationProblems>();

        group.MapGet("/schema", GetSchemaAsync);
        group.MapGet("/me/relations", GetMyRelationsAsync);
        group.MapPost("/relations", GrantRelationAsync);
        group.MapPost("/relations/revoke", RevokeRelationAsync);
        group.MapGet("/check", CheckAsync);

        return app;
    }

    private static async Task<IResult> GetSchemaAsync([FromServices] IAuthorizationModule authorization)
    {
        var resources = await authorization.ExecuteQueryAsync<GetAccessSchemaQuery, List<AccessResourceDto>>(new GetAccessSchemaQuery());
        return TypedResults.Ok(resources
            .Select(r => new AccessResourceSnapshot(r.Type, r.Module,
                r.Relations.Select(x => new AccessRelationSnapshot(x.Name, x.SubjectType, x.Grantable)).ToList(),
                r.Permissions.Select(p => new AccessPermissionSnapshot(p.Code, p.Expression)).ToList()))
            .ToList());
    }

    private static async Task<IResult> GetMyRelationsAsync(ClaimsPrincipal user, [FromServices] IAuthorizationModule authorization)
    {
        var tuples = await authorization.ExecuteQueryAsync<GetMyRelationsQuery, List<RelationTupleDto>>(new GetMyRelationsQuery(user.SenderId()));
        return TypedResults.Ok(tuples
            .Select(t => new RelationTupleSnapshot(t.ObjectType, t.ObjectId, t.Relation, t.SubjectType, t.SubjectId))
            .ToList());
    }

    private static async Task<IResult> GrantRelationAsync(ClaimsPrincipal user, RelationRequest request, [FromServices] IAuthorizationModule authorization)
    {
        await authorization.ExecuteCommandAsync(new GrantRelationCommand(user.SenderId(), request.ObjectType, request.ObjectId, request.Relation,
            request.SubjectType, request.SubjectId));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> RevokeRelationAsync(ClaimsPrincipal user, RelationRequest request, [FromServices] IAuthorizationModule authorization)
    {
        await authorization.ExecuteCommandAsync(new RevokeRelationCommand(user.SenderId(), request.ObjectType, request.ObjectId, request.Relation,
            request.SubjectType, request.SubjectId));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> CheckAsync(ClaimsPrincipal user, [FromQuery] string permission, [FromQuery] string objectId,
        [FromServices] IAuthorizationModule authorization)
    {
        var check = await authorization.ExecuteQueryAsync<CheckAccessQuery, AccessCheckDto>(new CheckAccessQuery(user.SenderId(), permission, objectId));
        return TypedResults.Ok(new AccessCheckSnapshot(check.PermissionCode, check.ObjectId, check.Allowed, check.Via));
    }
}