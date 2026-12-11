using Dara.Api.Problems;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.Access.Queries.CheckPermission;
using Dara.Modules.Authorization.Application.Access.Queries.Dtos;
using Dara.Modules.Authorization.Application.Access.Queries.GetAccessSchema;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Dara.Api.Authorization;

// may the acting client do this on that object: null when it may, otherwise the problem to answer with. A relation
// is written a moment after the command of its module, so a refusal is asked once more after about 200 ms. Then the
// read permission get_<resource> decides: without it the object does not exist for the caller (404 not_found), with
// it the caller sees the object but may not do this (403 forbidden). A resource without a read permission (for now
// client) is always 404. In Groups the client c7 is checked as member:c7, the same id
public sealed class PermissionChecker
{
    private static readonly TimeSpan RecheckDelay = TimeSpan.FromMilliseconds(200);

    private readonly IAuthorizationModule _authorization;
    private readonly TimeProvider _timeProvider;

    public PermissionChecker(IAuthorizationModule authorization, TimeProvider timeProvider)
    {
        _authorization = authorization;
        _timeProvider = timeProvider;
    }

    public async Task<ProblemHttpResult?> CheckAsync(ActingClient acting, ResourceType resource, PermissionName permission, Guid objectId,
        CancellationToken cancellationToken = default)
    {
        if (await IsAllowedAsync(acting, resource, permission, objectId))
            return null;

        await Task.Delay(RecheckDelay, _timeProvider, cancellationToken);
        if (await IsAllowedAsync(acting, resource, permission, objectId))
            return null;

        // asking about a permission the graph does not know throws, so the schema says first whether reading exists
        var read = new PermissionName($"get_{resource.Value}");
        if (read == permission || !await IsDeclaredAsync(resource, read))
            return ApiProblems.NotFound();

        return await IsAllowedAsync(acting, resource, read, objectId)
            ? ApiProblems.Forbidden()
            : ApiProblems.NotFound();
    }

    private Task<bool> IsAllowedAsync(ActingClient acting, ResourceType resource, PermissionName permission, Guid objectId)
    {
        return _authorization.ExecuteQueryAsync<CheckPermissionQuery, bool>(new CheckPermissionQuery(acting.ClientId, resource, permission, objectId));
    }

    private async Task<bool> IsDeclaredAsync(ResourceType resource, PermissionName permission)
    {
        var schema = await _authorization.ExecuteQueryAsync<GetAccessSchemaQuery, List<AccessResourceDto>>(new GetAccessSchemaQuery());
        return schema.Any(r => r.Type == resource.Value && r.Permissions.Any(p => p.Name == permission.Value));
    }
}
