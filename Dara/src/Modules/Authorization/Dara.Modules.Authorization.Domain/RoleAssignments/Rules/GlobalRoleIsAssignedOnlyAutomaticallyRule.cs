using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RoleAssignments.Rules;

// an additional role on every entity of a type comes only from the seed, never from the api
public class GlobalRoleIsAssignedOnlyAutomaticallyRule : IBuisnessRule
{
    private readonly bool _isGlobal;

    public GlobalRoleIsAssignedOnlyAutomaticallyRule(bool isGlobal)
    {
        _isGlobal = isGlobal;
    }

    public string Message => "A role on every entity of a type is granted and revoked only by the seed";

    public bool IsBroken()
    {
        return _isGlobal;
    }
}
