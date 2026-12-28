using Dara.BuildingBlocks.Application.AccessControl;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Events;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using static Dara.Modules.Authorization.UnitTests.TestGraph;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Authorization.UnitTests;

public class RelationTupleTests
{
    private static readonly RelationGraph Graph = TestGraph.Create();
    private static readonly Guid ObjectId = Guid.NewGuid(), SubjectId = Guid.NewGuid();

    [Fact]
    public void TupleSaysWhoIsInWhichRelationWithWhat()
    {
        var tuple = Grant(Folder, Viewer, Client);

        Assert.Equal(("folder", ObjectId.ToString(), "viewer"), (tuple.ObjectType, tuple.ObjectId, tuple.Relation));
        Assert.Equal(("client", SubjectId.ToString(), null), (tuple.SubjectType, tuple.SubjectId, tuple.SubjectRelation));
    }

    [Fact]
    public void TupleHasOnlyARelationTheGraphDeclaresWithItsSubjectType()
    {
        AssertBroken<RelationMustBeDeclaredRule>(() => Grant(Folder, Viewer, User));
        AssertBroken<RelationMustBeDeclaredRule>(() => Grant(Folder, Member, Client));
    }

    [Fact]
    public void CallerGrantsOnlyAGrantableRelation()
    {
        AssertBroken<RelationMustBeGrantableRule>(() => Grant(Folder, Owner, Client));
    }

    [Fact]
    public void GranterNeedsToManageTheAccessToTheObject()
    {
        AssertBroken<GranterMustManageAccessRule>(() => Grant(Folder, Viewer, Client, managesAccess: false));
    }

    [Fact]
    public void CallerTakesBackOnlyAGrantableRelation()
    {
        var owner = Existing(Owner);

        AssertBroken<RelationMustBeGrantableRule>(() => owner.Revoke(Graph, managesAccess: true));
        Assert.Empty(owner.DomainEvents);
    }

    [Fact]
    public void AccessIsTakenBackOnlyByWhoManagesIt()
    {
        var viewer = Existing(Viewer);

        AssertBroken<GranterMustManageAccessRule>(() => viewer.Revoke(Graph, managesAccess: false));
        Assert.Empty(viewer.DomainEvents);
    }

    [Fact]
    public void TakenBackAccessIsAnnouncedWithItsSubject()
    {
        var viewer = Existing(Viewer);

        viewer.Revoke(Graph, managesAccess: true);

        var revoked = Assert.IsType<RelationRevokedDomainEvent>(Assert.Single(viewer.DomainEvents));
        Assert.Equal(("folder", ObjectId.ToString(), "viewer"), (revoked.ObjectType, revoked.ObjectId, revoked.Relation));
        Assert.Equal(("client", SubjectId.ToString(), null), (revoked.SubjectType, revoked.SubjectId, revoked.SubjectRelation));
    }

    // the changes of a module can come in another order than it made them
    [Fact]
    public void OlderChangeOfTheModuleDoesNotUndoALaterOne()
    {
        var added = Create(Folder, Viewer, Client);
        added.Add(sourceSequence: 7);
        added.Remove(sourceSequence: 6);
        Assert.True(added.IsActive);

        var removed = Create(Folder, Viewer, Client);
        removed.Remove(sourceSequence: 7);
        removed.Add(sourceSequence: 6);
        Assert.False(removed.IsActive);
    }

    [Fact]
    public void ChangesOfOneEventAreMadeOneAfterAnother()
    {
        var tuple = Create(Folder, Viewer, Client);

        tuple.Remove(sourceSequence: 7);
        tuple.Add(sourceSequence: 7);

        Assert.True(tuple.IsActive);
    }

    // saved earlier by an event of a module, so it raised no event of its own
    private static RelationTuple Existing(RelationName relation)
    {
        var tuple = Create(Folder, relation, Client);
        tuple.Add(sourceSequence: 1);
        return tuple;
    }

    private static RelationTuple Grant(ResourceType resource, RelationName relation, ResourceType subject, bool managesAccess = true)
    {
        var tuple = Create(resource, relation, subject);
        tuple.Grant(Graph, managesAccess);
        return tuple;
    }

    private static RelationTuple Create(ResourceType resource, RelationName relation, ResourceType subject)
    {
        return RelationTuple.Create(Graph, resource.Value, ObjectId, relation.Value, new SubjectReference(subject.Value, SubjectId));
    }
}
