using Dara.Api.Authorization;
using Dara.Api.Modules.Authorization.Mapping;
using Dara.Api.Problems;
using Dara.BuildingBlocks.Application.AccessControl;
using Dara.Contracts.Authorization.Requests;
using Dara.Contracts.Authorization.Responses;
using Dara.Contracts.Authorization.Routes;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access.Queries.CheckPermission;
using Dara.Modules.Authorization.Application.Access.Queries.Dtos;
using Dara.Modules.Authorization.Application.Access.Queries.GetAccessSchema;
using Dara.Modules.Authorization.Application.RelationTuples.Commands.GrantRelation;
using Dara.Modules.Authorization.Application.RelationTuples.Commands.RevokeRelation;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.GetResourceRelations;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.GetSubjectRelations;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.AccessControl;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;
using Dara.Modules.Identity.Application.Users.Queries.GetUser;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Modules.Authorization.Endpoints;

// the schema of access, the relations of the acting client and of a resource, granting and revoking a relation and the
// check of a permission. No filter: the module itself checks the permission grant_<resource>_<relation> for granting,
// revoking and the relations of a resource (full consistency). A name of the request becomes ResourceType, RelationName
// or SubjectTypeRef here; an empty name or a resource with ':' or '#' is 400 before the module
public static class AuthorizationEndpoints
{
    public static IEndpointRouteBuilder MapAuthorizationEndpoints(this IEndpointRouteBuilder app)
    {
        var authorization = app.MapGroup(AuthorizationRoutes.Prefix);

        authorization.MapGet(AuthorizationRoutes.SchemaTemplate, GetAccessSchemaAsync);
        authorization.MapGet(AuthorizationRoutes.CheckTemplate, CheckPermissionAsync);
        authorization.MapGet(AuthorizationRoutes.MyRelationsTemplate, GetMyRelationsAsync);
        authorization.MapGet(AuthorizationRoutes.RelationsTemplate, GetResourceRelationsAsync);
        authorization.MapPost(AuthorizationRoutes.RelationsTemplate, GrantRelationAsync);
        authorization.MapDelete(AuthorizationRoutes.RelationsTemplate, RevokeRelationAsync);

        return app;
    }

    // from the graph in memory; a relation is grantable through the api when its resource has grant_<resource>_<relation>
    private static async Task<Ok<ListResponse<AccessResourceResponse>>> GetAccessSchemaAsync(IAuthorizationModule authorization)
    {
        var schema = await authorization.ExecuteQueryAsync<GetAccessSchemaQuery, List<AccessResourceDto>>(new GetAccessSchemaQuery());

        return TypedResults.Ok(new ListResponse<AccessResourceResponse>(schema.Select(r => r.ToResponse()).ToList()));
    }

    // for the acting client, e.g. the panel hides buttons; a pair of resource and permission outside the graph is 400
    // permission_not_declared, because the module throws for it
    private static async Task<Results<Ok<CheckPermissionResponse>, ProblemHttpResult>> CheckPermissionAsync(string resourceType,
        string permission, Guid resourceId, ActingClient acting, IAuthorizationModule authorization)
    {
        var schema = await authorization.ExecuteQueryAsync<GetAccessSchemaQuery, List<AccessResourceDto>>(new GetAccessSchemaQuery());
        var resource = schema.FirstOrDefault(r => r.Type == resourceType.Trim().ToLowerInvariant());
        var declared = resource?.Permissions.FirstOrDefault(p => p.Name == permission.Trim().ToLowerInvariant());
        if (resource is null || declared is null)
            return ApiProblems.BadRequest(AuthorizationErrorCodes.PermissionNotDeclared, $"'{resourceType}' has no permission '{permission}'");

        var allowed = await authorization.ExecuteQueryAsync<CheckPermissionQuery, bool>(new CheckPermissionQuery(acting.ClientId,
            new ResourceType(resource.Type), new PermissionName(declared.Name), resourceId));

        return TypedResults.Ok(new CheckPermissionResponse(allowed));
    }

    // the tuples whose subject is the acting client or its account
    private static async Task<Ok<ListResponse<RelationTupleResponse>>> GetMyRelationsAsync(ActingClient acting, IAuthorizationModule authorization)
    {
        var tuples = await authorization.ExecuteQueryAsync<GetSubjectRelationsQuery, List<RelationTupleDto>>(
            new GetSubjectRelationsQuery([new(IdentityAuth.Client.Value, acting.ClientId), new(IdentityAuth.User.Value, acting.UserId)]));

        return TypedResults.Ok(new ListResponse<RelationTupleResponse>(tuples.Select(t => t.ToResponse()).ToList()));
    }

    // who has which relation to the resource (the screen "who has access"); the module refuses a caller who grants none
    private static async Task<Results<Ok<ListResponse<RelationTupleResponse>>, ProblemHttpResult>> GetResourceRelationsAsync(
        string resourceType, Guid resourceId, ActingClient acting, IAuthorizationModule authorization)
    {
        if (TryResourceType(resourceType, out var resource) is { } invalid)
            return invalid;

        var tuples = await authorization.ExecuteQueryAsync<GetResourceRelationsQuery, List<RelationTupleDto>>(
            new GetResourceRelationsQuery(acting.ClientId, resource, resourceId));

        return TypedResults.Ok(new ListResponse<RelationTupleResponse>(tuples.Select(t => t.ToResponse()).ToList()));
    }

    // a relation without grant_<resource>_<relation> (e.g. owner) is 400 relation_not_grantable; granting again is 204 too.
    // The module of access knows no accounts, so the host asks for the one that gets the relation
    private static async Task<Results<NoContent, ProblemHttpResult>> GrantRelationAsync(GrantRelationRequest request, ActingClient acting,
        IAuthorizationModule authorization, IIdentityModule identity)
    {
        if (TryTupleKey(request.ResourceType, request.Relation, request.SubjectType, request.SubjectRelation, out var key) is { } invalid)
            return invalid;
        if (key.Subject.Type == IdentityAuth.User && await identity.ExecuteQueryAsync<GetUserQuery, UserDto?>(new GetUserQuery(request.SubjectId)) is null)
            return ApiProblems.NotFound();

        await authorization.ExecuteCommandAsync(new GrantRelationCommand(acting.ClientId, key.Resource, request.ResourceId, key.Relation,
            key.Subject, request.SubjectId));
        return TypedResults.NoContent();
    }

    // the whole key of the tuple in the query, its id never leaves the module; no such tuple is 404 relation_not_found
    private static async Task<Results<NoContent, ProblemHttpResult>> RevokeRelationAsync(string resourceType, Guid resourceId, string relation,
        string subjectType, Guid subjectId, string? subjectRelation, ActingClient acting, IAuthorizationModule authorization)
    {
        if (TryTupleKey(resourceType, relation, subjectType, subjectRelation, out var key) is { } invalid)
            return invalid;

        await authorization.ExecuteCommandAsync(new RevokeRelationCommand(acting.ClientId, key.Resource, resourceId, key.Relation,
            key.Subject, subjectId));
        return TypedResults.NoContent();
    }

    private static ProblemHttpResult? TryResourceType(string name, out ResourceType resource)
    {
        try
        {
            resource = new ResourceType(name);
            return null;
        }
        catch (ArgumentException exception)
        {
            resource = default;
            return ApiProblems.BadRequest(AuthorizationErrorCodes.RelationNotDeclared, exception.Message);
        }
    }

    // a name the types refuse can be in no relation of the graph
    private static ProblemHttpResult? TryTupleKey(string resourceType, string relation, string subjectType, string? subjectRelation,
        out (ResourceType Resource, RelationName Relation, SubjectTypeRef Subject) key)
    {
        try
        {
            var subjectSet = string.IsNullOrWhiteSpace(subjectRelation) ? (RelationName?)null : new RelationName(subjectRelation);
            key = (new ResourceType(resourceType), new RelationName(relation), new SubjectTypeRef(new ResourceType(subjectType), subjectSet));
            return null;
        }
        catch (ArgumentException exception)
        {
            key = default;
            return ApiProblems.BadRequest(AuthorizationErrorCodes.RelationNotDeclared, exception.Message);
        }
    }
}
