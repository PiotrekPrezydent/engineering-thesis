using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RoleAssignments;
using Dara.Modules.Authorization.Domain.RoleAssignments.Rules;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.UnitTests;

public class RoleAssignmentTests
{
    private static readonly SchemaRole Reader = TestSchema.Compiled().FindRole("Groups.Reader")!;
    private const string Group = "g";
    private const string Subject = "client";

    private static readonly GranterAccess Owner = new(HasManageAccess: true, HoldsAManagingRole: true, IsServerAdmin: false);
    private static readonly GranterAccess ServerAdmin = new(false, false, IsServerAdmin: true);

    [Fact]
    public void AnAssignmentTakesTheTypeOfItsRoleAndTheSeedMayAssignItOnEveryEntity()
    {
        var assignment = RoleAssignment.Assign(Subject, Reader, Group);
        var global = RoleAssignment.Assign(Subject, Reader, RoleAssignment.AllEntities);

        Assert.Equal(("Groups.Reader", "Groups.Group", Group, Subject), (assignment.RoleCode, assignment.ObjectType, assignment.ObjectId, assignment.SubjectId));
        Assert.Equal("*", global.ObjectId);
        Assert.Equal(new HeldRole("Groups.Reader", "Groups.Group", Group), assignment.ToHeldRole());
    }

    [Fact]
    public void AGranterWithoutManageAccessOrAManagingRoleIsRefused()
    {
        var noAccess = Assert.Throws<BuisnessRuleValidationException>(() =>
            RoleAssignment.Grant(Subject, Reader, Group, Owner with { HasManageAccess = false }, new Checker(false)));
        var noRole = Assert.Throws<BuisnessRuleValidationException>(() =>
            RoleAssignment.Grant(Subject, Reader, Group, Owner with { HoldsAManagingRole = false }, new Checker(false)));

        Assert.IsType<GranterMustManageAccessRule>(noAccess.BrokenRule);
        Assert.IsType<GranterMustManageTheRoleRule>(noRole.BrokenRule);
    }

    [Fact]
    public void NobodyGrantsARoleOnEveryEntityOrTheSameRoleTwice()
    {
        var global = Assert.Throws<BuisnessRuleValidationException>(() =>
            RoleAssignment.Grant(Subject, Reader, RoleAssignment.AllEntities, ServerAdmin, new Checker(false)));
        var twice = Assert.Throws<BuisnessRuleValidationException>(() =>
            RoleAssignment.Grant(Subject, Reader, Group, Owner, new Checker(true)));

        Assert.IsType<GlobalRoleIsAssignedOnlyAutomaticallyRule>(global.BrokenRule);
        Assert.IsType<RoleCannotBeAssignedTwiceRule>(twice.BrokenRule);
    }

    [Fact]
    public void TheServerAdminGrantsAndRevokesAboveTheRules()
    {
        var assignment = RoleAssignment.Grant(Subject, Reader, Group, ServerAdmin, new Checker(false));

        assignment.Revoke(ServerAdmin);
        Assert.Throws<BuisnessRuleValidationException>(() => assignment.Revoke(new GranterAccess(true, false, false)));
    }

    private sealed class Checker(bool assigned) : IRoleAssignmentChecker
    {
        public bool IsAssigned(string subjectId, string roleCode, string objectId) => assigned;
    }
}
