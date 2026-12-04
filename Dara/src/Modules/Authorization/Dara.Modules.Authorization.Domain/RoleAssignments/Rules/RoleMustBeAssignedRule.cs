using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RoleAssignments.Rules;

// only a role the client has on the entity can be revoked
public class RoleMustBeAssignedRule : IBuisnessRule
{
    private readonly RoleAssignment? _assignment;

    public RoleMustBeAssignedRule(RoleAssignment? assignment)
    {
        _assignment = assignment;
    }

    public string Message => "The client does not have the role on this entity";

    public bool IsBroken()
    {
        return _assignment is null;
    }
}
