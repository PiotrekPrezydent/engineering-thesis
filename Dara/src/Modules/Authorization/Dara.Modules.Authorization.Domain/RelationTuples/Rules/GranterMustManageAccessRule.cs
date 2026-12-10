namespace Dara.Modules.Authorization.Domain.RelationTuples.Rules;

// only a caller with the grant permission of the relation on the object gives it and takes it back
public class GranterMustManageAccessRule : IBusinessRule
{
    private readonly bool _managesAccess;

    public GranterMustManageAccessRule(bool managesAccess)
    {
        _managesAccess = managesAccess;
    }

    public string Message => "The caller does not manage access to this entity";

    public bool IsBroken()
    {
        return !_managesAccess;
    }
}
