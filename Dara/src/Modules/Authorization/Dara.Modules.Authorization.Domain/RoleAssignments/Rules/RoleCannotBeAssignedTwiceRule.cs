using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.RoleAssignments.Rules;

public class RoleCannotBeAssignedTwiceRule : IBuisnessRule
{
    private readonly string _subjectId;
    private readonly string _roleCode;
    private readonly string _objectId;
    private readonly IRoleAssignmentChecker _checker;

    public RoleCannotBeAssignedTwiceRule(string subjectId, string roleCode, string objectId, IRoleAssignmentChecker checker)
    {
        _subjectId = subjectId;
        _roleCode = roleCode;
        _objectId = objectId;
        _checker = checker;
    }

    public string Message => "The client has the role on this entity already";

    public bool IsBroken()
    {
        return _checker.IsAssigned(_subjectId, _roleCode, _objectId);
    }
}
