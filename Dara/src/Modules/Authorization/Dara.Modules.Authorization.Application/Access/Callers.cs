using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Integration.Authorization;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.Application.Access;

internal static class Callers
{
    // the calling client with its additional roles
    public static CallerAccess Of(Guid senderId, IEnumerable<RoleAssignment> assignments)
    {
        return new CallerAccess(EntityIds.Of(senderId), assignments.Select(a => a.ToHeldRole()).ToList());
    }

    // what the client that grants or revokes the role holds on the entity: "<type>:manage_access" there, a role there
    // that manages the role, and authorization.server#admin
    public static Task<GranterAccess> ReadGranterAsync(AccessEvaluator evaluator, CompiledSchema schema, CallerAccess caller,
        SchemaRole role, string objectId)
    {
        return ReadGranterAsync(evaluator, schema, caller, role.EntityType, [role.Code], objectId);
    }

    // the same for several roles of one type (those a managed relation gives): a managing role for every one of them
    public static async Task<GranterAccess> ReadGranterAsync(AccessEvaluator evaluator, CompiledSchema schema, CallerAccess caller,
        string entityType, IReadOnlyCollection<string> roleCodes, string objectId)
    {
        var isServerAdmin = (await evaluator.CheckPermissionAsync(caller, AuthorizationAccessControl.AdministerPermission, RoleAssignment.AllEntities)).Allowed;
        var hasManageAccess = (await evaluator.CheckPermissionAsync(caller, EntityTypeDefinition.ManageAccessPermissionCodeOf(entityType), objectId)).Allowed;
        var held = new Dictionary<string, bool>(StringComparer.Ordinal);
        var managesEvery = roleCodes.Count > 0;
        foreach (var roleCode in roleCodes)
        {
            var managed = false;
            foreach (var managing in schema.Model.Roles.Where(r => r.EntityType == entityType && r.ManageableRoleCodes.Contains(roleCode)))
            {
                if (!held.TryGetValue(managing.Code, out var holds))
                    held[managing.Code] = holds = (await evaluator.CheckRoleAsync(caller, managing.Code, objectId)).Allowed;
                if (!holds)
                    continue;
                managed = true;
                break;
            }

            if (managed)
                continue;
            managesEvery = false;
            break;
        }

        return new GranterAccess(hasManageAccess, managesEvery, isServerAdmin);
    }
}
