using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access.Schema;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using static Dara.Modules.Authorization.UnitTests.TestSchema;

namespace Dara.Modules.Authorization.UnitTests;

public class RelationTupleTests
{
    private static readonly AccessSchemaStore Schema = CreateStore();
    private static readonly string ObjectId = Guid.NewGuid().ToString(), SubjectId = Guid.NewGuid().ToString();

    [Fact]
    public void ATupleHasOnlyARelationTheSchemaDeclaresWithItsSubjectType()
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
        var owner = RelationTuple.Create(Folder.Name, ObjectId, Owner.Name, Client.Name, SubjectId);

        var error = Assert.Throws<BusinessRuleValidationException>(() => owner.Revoke(IsGrantable(Folder, Owner), managesAccess: true));

        Assert.IsType<RelationMustBeGrantableRule>(error.BrokenRule);
    }

    // what the schema says comes from the store, like in the command handler
    private static RelationTuple Grant(Resource resource, Relation relation, Resource subject, bool managesAccess = true)
    {
        var isDeclared = Schema.IsRelationDeclared(resource.Name, relation.Name, subject.Name);
        return RelationTuple.Grant(resource.Name, ObjectId, relation.Name, subject.Name, SubjectId, isDeclared, IsGrantable(resource, relation), managesAccess);
    }

    private static bool IsGrantable(Resource resource, Relation relation) => Schema.FindGrantPermission(resource.Name, relation.Name) is not null;
}
