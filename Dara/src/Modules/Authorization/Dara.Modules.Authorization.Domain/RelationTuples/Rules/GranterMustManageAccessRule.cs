using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// only a caller with the permission manage_access on the object, or the administrator of the server, grants and
// revokes its relations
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
