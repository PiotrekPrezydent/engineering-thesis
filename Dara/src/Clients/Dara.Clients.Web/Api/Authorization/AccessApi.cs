using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Authorization.Requests;
using Dara.Contracts.Authorization.Responses;
using Dara.Contracts.Authorization.Routes;

namespace Dara.Clients.Web.Api.Authorization;

// relations and permissions: the schema, my relations, the relations of a resource, granting and revoking, and the
// check that hides the buttons the caller may not use
public sealed class AccessApi(PanelHttp http)
{
    private static readonly TimeSpan[] OwnerPauses = new[] { 100, 200, 400, 800, 1500, 3000 }.Select(ms => TimeSpan.FromMilliseconds(ms)).ToArray();

    public Task<ApiResult<List<AccessResourceResponse>>> GetSchemaAsync(CancellationToken cancellation = default)
        => http.GetListAsync<AccessResourceResponse>(AuthorizationRoutes.Schema, cancellation);

    public Task<ApiResult<List<RelationTupleResponse>>> GetMyRelationsAsync(CancellationToken cancellation = default)
        => http.GetListAsync<RelationTupleResponse>(AuthorizationRoutes.MyRelations, cancellation);

    public Task<ApiResult<List<RelationTupleResponse>>> GetRelationsAsync(string resourceType, Guid resourceId, CancellationToken cancellation = default)
        => http.GetListAsync<RelationTupleResponse>(AuthorizationRoutes.RelationsOf(resourceType, resourceId), cancellation);

    // 400 relation_not_declared or relation_not_grantable
    public Task<ApiResult> GrantAsync(GrantRelationRequest request, CancellationToken cancellation = default)
        => http.PostAsync(AuthorizationRoutes.Relations, request, cancellation);

    // the key of the relation goes in the query; 404 relation_not_found
    public Task<ApiResult> RevokeAsync(RelationTupleResponse relation, CancellationToken cancellation = default)
        => http.DeleteAsync(AuthorizationRoutes.RevokeRelation(relation.ResourceType, relation.ResourceId, relation.Relation,
            relation.SubjectType, relation.SubjectId, relation.SubjectRelation), cancellation);

    public Task<ApiResult<CheckPermissionResponse>> CheckAsync(string resourceType, string permission, Guid resourceId,
        CancellationToken cancellation = default)
        => http.GetAsync<CheckPermissionResponse>(AuthorizationRoutes.Check(resourceType, permission, resourceId), cancellation);

    // the relation of the owner is written a moment after the resource, so without this wait the page of a new resource would
    // show its owner nothing to do. After the last pause the page opens anyway, it has a Refresh
    public async Task WaitForOwnerAsync(string resourceType, string ownerPermission, Guid resourceId, CancellationToken cancellation = default)
    {
        foreach (var pause in OwnerPauses)
        {
            var check = await CheckAsync(resourceType, ownerPermission, resourceId, cancellation);
            if (!check.Ok || check.Value!.Allowed)
                return;

            await Task.Delay(pause, cancellation);
        }
    }

    // which of the permissions the caller has; one failed check fails the whole answer
    public async Task<ApiResult<HashSet<string>>> GetAllowedAsync(string resourceType, IReadOnlyList<string> permissions, Guid resourceId,
        CancellationToken cancellation = default)
    {
        var checks = await Task.WhenAll(permissions.Select(p => CheckAsync(resourceType, p, resourceId, cancellation)));
        return checks.FirstOrDefault(c => !c.Ok) is { } failed
            ? ApiResult<HashSet<string>>.Fail(failed.Problem!)
            : ApiResult<HashSet<string>>.Success(permissions.Where((_, i) => checks[i].Value?.Allowed == true).ToHashSet());
    }
}
