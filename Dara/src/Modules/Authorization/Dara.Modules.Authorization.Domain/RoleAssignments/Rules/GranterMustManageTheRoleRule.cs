using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RoleAssignments.Rules;

// no escalation: a client grants or revokes a role (or a relation that gives roles) only when, for every such role, a
// role it holds on that entity lists it among its manageable roles (an owner all of the ladder, an admin fewer)
public class GranterMustManageTheRoleRule : IBuisnessRule
{
    private readonly GranterAccess _granter;
    private readonly string _roleCode;

    public GranterMustManageTheRoleRule(GranterAccess granter, string roleCode)
    {
        _granter = granter;
        _roleCode = roleCode;
    }

    public string Message => $"No role of the caller on this entity manages the role {_roleCode}" + (_roleCode.Contains(',') ? " (every one of them)" : "");

    public bool IsBroken()
    {
        return !_granter.ManagesTheRole;
    }
}
