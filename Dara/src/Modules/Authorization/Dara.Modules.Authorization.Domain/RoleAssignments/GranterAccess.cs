using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RoleAssignments;

// what the client that grants or revokes an additional role holds on its entity, as the AccessEvaluator found it:
// the permission "<type>.manage_access" there (by a relation or an additional role), a role there whose
// ManageableRoleCodes list the role, and whether it is the administrator of the server (above the rules)
public sealed record GranterAccess(bool HasManageAccess, bool HoldsAManagingRole, bool IsServerAdmin) : IValueObject
{
    public bool ManagesAccess => IsServerAdmin || HasManageAccess;

    public bool ManagesTheRole => IsServerAdmin || HoldsAManagingRole;
}
