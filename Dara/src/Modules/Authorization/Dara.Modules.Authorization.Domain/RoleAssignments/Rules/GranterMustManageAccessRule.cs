using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RoleAssignments.Rules;

// only a client with the permission that manages access to the entity ("<type>.manage_access"), by a relation or an
// additional role, grants and revokes additional roles on it
public class GranterMustManageAccessRule : IBuisnessRule
{
    private readonly GranterAccess _granter;

    public GranterMustManageAccessRule(GranterAccess granter)
    {
        _granter = granter;
    }

    public string Message => "The caller does not manage access to this entity";

    public bool IsBroken()
    {
        return !_granter.ManagesAccess;
    }
}
