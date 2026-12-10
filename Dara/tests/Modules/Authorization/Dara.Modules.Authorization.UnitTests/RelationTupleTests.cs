using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using static Dara.Modules.Authorization.UnitTests.TestGraph;

namespace Dara.Modules.Authorization.UnitTests;

public class RelationTupleTests
{
    private static readonly RelationGraph Graph = Create();
    private static readonly string ObjectId = Guid.NewGuid().ToString(), SubjectId = Guid.NewGuid().ToString();

    [Fact]
    public void ATupleHasOnlyARelationTheGraphDeclaresWithItsSubjectType()
    {
        var tuple = Grant(Folder, Viewer, Client);
        var wrongSubject = Assert.Throws<BusinessRuleValidationException>(() => Grant(Folder, Viewer, User));
        var unknown = Assert.Throws<BusinessRuleValidationException>(() => Grant(Folder, Member, Client));

        Assert.Equal(("folder", ObjectId, "viewer", "client", SubjectId), (tuple.ObjectType, tuple.ObjectId, tuple.Relation, tuple.SubjectType, tuple.SubjectId));
        Assert.IsType<RelationMustBeDeclaredRule>(wrongSubject.BrokenRule);
        Assert.IsType<RelationMustBeDeclaredRule>(unknown.BrokenRule);
    }

    [Fact]
    public void ACallerGrantsOnlyAGrantableRelation()
    {
        var error = Assert.Throws<BusinessRuleValidationException>(() => Grant(Group, Member, Client));

        Assert.IsType<RelationMustBeGrantableRule>(error.BrokenRule);
    }

    [Fact]
    public void AGranterNeedsToManageTheAccessToTheObject()
    {
        var refused = Assert.Throws<BusinessRuleValidationException>(() => Grant(Folder, Viewer, Client, managesAccess: false));

        Assert.IsType<GranterMustManageAccessRule>(refused.BrokenRule);
    }

    [Fact]
    public void ARevokeHasTheTermsOfAGrant()
    {
        var owner = RelationTuple.Create(Folder.Value, ObjectId, Owner.Value, Client.Value, SubjectId);

        var error = Assert.Throws<BusinessRuleValidationException>(() => owner.Revoke(IsGrantable(Folder, Owner), managesAccess: true));

        Assert.IsType<RelationMustBeGrantableRule>(error.BrokenRule);
    }

    // what the graph says comes from the caller, like in the command handler
    private static RelationTuple Grant(ResourceType resource, RelationName relation, ResourceType subject, bool managesAccess = true)
    {
        var isDeclared = Graph.IsRelationAllowed(resource.Value, relation.Value, subject.Value, null);
        return RelationTuple.Grant(resource.Value, ObjectId, relation.Value, subject.Value, SubjectId, isDeclared, IsGrantable(resource, relation), managesAccess);
    }

    private static bool IsGrantable(ResourceType resource, RelationName relation) => Graph.FindGrantPermission(resource.Value, relation.Value) is not null;
}
