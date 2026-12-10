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
    private static readonly Guid ObjectId = Guid.NewGuid(), SubjectId = Guid.NewGuid();

    [Fact]
    public void ATupleHasOnlyARelationTheGraphDeclaresWithItsSubjectType()
    {
        var tuple = Grant(Folder, Viewer, Client);
        var wrongSubject = Assert.Throws<BusinessRuleValidationException>(() => Grant(Folder, Viewer, User));
        var unknown = Assert.Throws<BusinessRuleValidationException>(() => Grant(Folder, Member, Client));

        Assert.Equal(("folder", ObjectId.ToString(), "viewer"), (tuple.ObjectType, tuple.ObjectId, tuple.Relation));
        Assert.Equal(("client", SubjectId.ToString(), null), (tuple.SubjectType, tuple.SubjectId, tuple.SubjectRelation));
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
        var owner = RelationTuple.Create(Graph, Folder.Value, ObjectId, Owner.Value, new SubjectReference(Client.Value, SubjectId));

        var error = Assert.Throws<BusinessRuleValidationException>(() => owner.Revoke(Graph, managesAccess: true));

        Assert.IsType<RelationMustBeGrantableRule>(error.BrokenRule);
    }

    private static RelationTuple Grant(ResourceType resource, RelationName relation, ResourceType subject, bool managesAccess = true)
    {
        return RelationTuple.Grant(Graph, resource.Value, ObjectId, relation.Value, new SubjectReference(subject.Value, SubjectId), managesAccess);
    }
}
