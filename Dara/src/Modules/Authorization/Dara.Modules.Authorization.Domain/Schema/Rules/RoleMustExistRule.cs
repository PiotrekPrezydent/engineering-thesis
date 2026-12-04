using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Schema.Rules;

// only a role some module declares can be granted or revoked
public class RoleMustExistRule : IBuisnessRule
{
    private readonly SchemaRole? _role;

    public RoleMustExistRule(SchemaRole? role)
    {
        _role = role;
    }

    public string Message => "The role does not exist";

    public bool IsBroken()
    {
        return _role is null;
    }
}
