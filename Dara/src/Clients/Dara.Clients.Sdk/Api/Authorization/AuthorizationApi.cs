using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Authorization.Responses;
using Dara.Contracts.Authorization.Routes;
using Dara.Contracts.Http;

namespace Dara.Clients.Sdk.Api.Authorization;

// the schema of access, the relations of the caller and of its resources, the check of a permission of the caller; only the
// panel gives and takes back relations
public sealed class AuthorizationApi
{
    private readonly DaraHttpClient _http;

    internal AuthorizationApi(DaraHttpClient http)
    {
        _http = http;
    }

    public Task<ListResponse<AccessResourceResponse>> GetSchemaAsync(CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<AccessResourceResponse>>(AuthorizationRoutes.Schema, cancellationToken);
    }

    public Task<ListResponse<RelationTupleResponse>> GetMyRelationsAsync(CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<RelationTupleResponse>>(AuthorizationRoutes.MyRelations, cancellationToken);
    }

    public Task<ListResponse<RelationTupleResponse>> GetRelationsAsync(string resourceType, Guid resourceId,
        CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<RelationTupleResponse>>(AuthorizationRoutes.RelationsOf(resourceType, resourceId),
            cancellationToken);
    }

    // may the caller do this, e.g. get_group on one group
    public async Task<bool> CheckAsync(string resourceType, string permission, Guid resourceId,
        CancellationToken cancellationToken = default)
    {
        var answer = await _http.GetAsync<CheckPermissionResponse>(AuthorizationRoutes.Check(resourceType, permission, resourceId),
            cancellationToken);
        return answer.Allowed;
    }
}
