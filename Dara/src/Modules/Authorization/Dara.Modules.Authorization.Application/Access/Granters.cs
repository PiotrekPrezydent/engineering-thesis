using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;

namespace Dara.Modules.Authorization.Application.Access;

internal static class Granters
{
    // what the caller that grants or revokes a relation of the object holds: manage_access there, or administer on the
    // server
    public static async Task<GranterAccess> ReadAsync(AccessEvaluator evaluator, string callerId, string objectType, string objectId)
    {
        var manages = await evaluator.CheckAsync(callerId, SchemaPermission.ManageAccessOf(objectType), objectId);
        var administers = await evaluator.CheckAsync(callerId, ServerPermission.Administer.Value, AuthorizationAccessControl.ServerId);
        return new GranterAccess(manages.Allowed, administers.Allowed);
    }
}