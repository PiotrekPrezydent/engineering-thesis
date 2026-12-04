using System.Security.Claims;
using Dara.Api.Common.Authentication;
using Dara.Api.Common.Authorization;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access.CheckAccess;
using Dara.Modules.Authorization.Application.RelationTuples.GrantRelation;
using Dara.Modules.Authorization.Application.RelationTuples.RevokeRelation;
using Dara.Modules.Authorization.Application.RoleAssignments.GetMyAssignments;
using Dara.Modules.Authorization.Application.RoleAssignments.GrantRole;
using Dara.Modules.Authorization.Application.RoleAssignments.RevokeRole;
using Dara.Modules.Authorization.Application.Schema.GetRoles;
using Dara.Contracts.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dara.Api.Modules.Authorization;

// anyone with a session calls them, a client by its token or the panel client by the panel cookie, as itself (the
// caller); who may grant and revoke an additional role decides the schema (the permission that manages access on the
// entity and a role there that manages the role, both held through the relations or an additional role), checked by
// the rules of Authorization (403); a relation managed through the api (a rung of a ladder marked Manageable) the same
// way; check tells whether the caller holds a permission on an entity and why (ADR-0035)
public static class AuthorizationEndpoints
{
    public static IEndpointRouteBuilder MapAuthorizationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(AuthorizationRoutes.Group)
            .RequireAuthorization()
            .AddEndpointFilter<AuthorizationProblems>();

        group.MapGet("/roles", GetRolesAsync);
        group.MapGet("/me/assignments", GetMyAssignmentsAsync);
        group.MapPost("/assignments", GrantAsync);
        group.MapPost("/assignments/revoke", RevokeAsync);
        group.MapPost("/relations", GrantRelationAsync);
        group.MapPost("/relations/revoke", RevokeRelationAsync);
        group.MapGet("/check", CheckAsync);

        return app;
    }

    private static async Task<IResult> GetRolesAsync([FromServices] IAuthorizationModule authorization)
    {
        var roles = await authorization.ExecuteQueryAsync<GetRolesQuery, List<RoleDto>>(new GetRolesQuery());
        return TypedResults.Ok(roles.Select(r => new RoleSnapshot(r.Code, r.EntityType, r.Module, r.PermissionCodes, r.ManageableRoleCodes)).ToList());
    }

    private static async Task<IResult> GetMyAssignmentsAsync(ClaimsPrincipal user, [FromServices] IAuthorizationModule authorization)
    {
        var assignments = await authorization.ExecuteQueryAsync<GetMyAssignmentsQuery, List<RoleAssignmentDto>>(
            new GetMyAssignmentsQuery(user.SenderId()));
        return TypedResults.Ok(assignments
            .Select(a => new RoleAssignmentSnapshot(a.SubjectId, a.RoleCode, a.ObjectType, a.ObjectId, a.PermissionCodes))
            .ToList());
    }

    private static async Task<IResult> GrantAsync(ClaimsPrincipal user, RoleAssignmentRequest request, [FromServices] IAuthorizationModule authorization)
    {
        await authorization.ExecuteCommandAsync(new GrantRoleCommand(user.SenderId(), request.SubjectId, request.RoleCode, request.ObjectId));
        return TypedResults.NoContent();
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

    private static async Task<IResult> RevokeAsync(ClaimsPrincipal user, RoleAssignmentRequest request, [FromServices] IAuthorizationModule authorization)
    {
        await authorization.ExecuteCommandAsync(new RevokeRoleCommand(user.SenderId(), request.SubjectId, request.RoleCode, request.ObjectId));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> CheckAsync(ClaimsPrincipal user, [FromQuery] string permission, [FromQuery] string objectId,
        [FromServices] IAuthorizationModule authorization)
    {
        var check = await authorization.ExecuteQueryAsync<CheckAccessQuery, AccessCheckDto>(new CheckAccessQuery(user.SenderId(), permission, objectId));
        return TypedResults.Ok(new AccessCheckSnapshot(check.PermissionCode, check.ObjectId, check.Allowed, check.Via));
    }
}
