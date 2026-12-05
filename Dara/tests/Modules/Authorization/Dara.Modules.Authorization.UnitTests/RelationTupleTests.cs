using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using static Dara.Modules.Authorization.UnitTests.TestSchema;

namespace Dara.Modules.Authorization.UnitTests;

public class RelationTupleTests
{
    private static readonly AccessSchema Schema = Create();
    private static readonly GranterAccess Manager = new(HasManageAccess: true, IsServerAdmin: false);

    [Fact]
    public void AModuleEstablishesOnlyARelationTheSchemaDeclaresWithItsSubjectType()
    {
        var tuple = RelationTuple.Establish(Schema, Group, "g", "member", Client, "d");
        var wrongSubject = Assert.Throws<BuisnessRuleValidationException>(() => RelationTuple.Establish(Schema, Group, "g", "member", User, "u"));
        var unknown = Assert.Throws<BuisnessRuleValidationException>(() => RelationTuple.Establish(Schema, Group, "g", "reader", Client, "d"));

        Assert.Equal((Group, "g", "member", Client, "d"), (tuple.ObjectType, tuple.ObjectId, tuple.Relation, tuple.SubjectType, tuple.SubjectId));
        Assert.IsType<RelationMustBeDeclaredRule>(wrongSubject.BrokenRule);
        Assert.IsType<RelationMustBeDeclaredRule>(unknown.BrokenRule);
    }

    [Fact]
    public void ACallerGrantsOnlyAGrantableRelation()
    {
        var error = Assert.Throws<BuisnessRuleValidationException>(() =>
            RelationTuple.Grant(Schema, Group, "g", "member", Client, "d", Manager, isEstablished: false));

        Assert.IsType<RelationMustBeGrantableRule>(error.BrokenRule);
    }

    [Fact]
    public void AGranterNeedsManageAccessOnTheObjectOrToAdministerTheServer()
    {
        var refused = Assert.Throws<BuisnessRuleValidationException>(() =>
            RelationTuple.Grant(Schema, Folder, "f", "viewer", Client, "d", new GranterAccess(false, false), isEstablished: false));
        var admin = RelationTuple.Grant(Schema, Folder, "f", "viewer", Client, "d", new GranterAccess(false, IsServerAdmin: true), isEstablished: false);

        Assert.IsType<GranterMustManageAccessRule>(refused.BrokenRule);
        Assert.Equal("viewer", admin.Relation);
    }

    [Fact]
    public void NobodyGrantsTheSameRelationTwiceAndARevokeHasTheTermsOfAGrant()
    {
        var twice = Assert.Throws<BuisnessRuleValidationException>(() =>
            RelationTuple.Grant(Schema, Folder, "f", "viewer", Client, "d", Manager, isEstablished: true));
        var owner = RelationTuple.Establish(Schema, Folder, "f", "owner", Client, "d");
        var revokeOwner = Assert.Throws<BuisnessRuleValidationException>(() => owner.Revoke(Schema, Manager));

        Assert.IsType<RelationCannotBeEstablishedTwiceRule>(twice.BrokenRule);
        Assert.IsType<RelationMustBeGrantableRule>(revokeOwner.BrokenRule);
    }
}
