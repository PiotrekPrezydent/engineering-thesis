using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Authorization.Domain.RelationTuples;
using Dara.Modules.Authorization.Domain.RelationTuples.Rules;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.UnitTests;

public class AuthorizationSchemaTests
{
    [Fact]
    public void TheStoredSchemaRestoresTheSamePaths()
    {
        var compiled = TestSchema.Compiled();

        var restored = AuthorizationSchema.Create(compiled, DateTime.UtcNow).Restore();

        Assert.Equal(compiled.Hash, restored.Hash);
        foreach (var role in compiled.Model.Roles)
            Assert.Equal(compiled.PathsOf(role.Code).Select(p => p.ToJson()), restored.PathsOf(role.Code).Select(p => p.ToJson()));
    }

    [Fact]
    public void TheSameSchemaChangesNothingAndAChangedOneNamesWhatDisappears()
    {
        var stored = AuthorizationSchema.Create(TestSchema.Compiled(), DateTime.UtcNow);
        var model = TestSchema.Model(r => r.Where(x => x.Key != "Groups.Group#member").ToList());
        model = model with { Roles = model.Roles.Where(r => r.Code != "Docs.FolderOwner").Select(r => r with { SubordinateCodes = [] }).ToList() };
        model = model with
        {
            Relations = model.Relations.Select(r => r with { Passes = r.Passes.Where(p => p.ObjectRole != "Docs.FolderOwner").ToList() })
                .Where(r => r.GrantCodes.Count > 0 || r.Passes.Count > 0).ToList()
        };
        var changed = SchemaCompiler.Compile(model);

        Assert.Null(stored.Replace(TestSchema.Compiled(), DateTime.UtcNow));
        var change = stored.Replace(changed, DateTime.UtcNow);

        Assert.NotNull(change);
        Assert.Equal(["Docs.Folder#owner", "Groups.Group#member"], change.RemovedRelations.Order(StringComparer.Ordinal));
        Assert.Equal(["Docs.FolderOwner"], change.RemovedRoles);
        Assert.Equal(changed.Hash, stored.Hash);
    }

    [Fact]
    public void ATupleNeedsADeclaredRelationAndOnlyAGrantIsPublic()
    {
        var schema = TestSchema.Compiled();

        var member = RelationTuple.Establish(schema, "Groups.Group", "g", "member", "Identity.Client", "m");
        var publicFolder = RelationTuple.Establish(schema, "Docs.Folder", "f", "viewer", "Identity.Client", "*");

        Assert.Equal(("Groups.Group", "g", "member", "Identity.Client", "m"),
            (member.ObjectType, member.ObjectId, member.Relation, member.SubjectType, member.SubjectId));
        Assert.Equal("*", publicFolder.SubjectId);
        Assert.IsType<RelationMustBeDeclaredRule>(Assert.Throws<BuisnessRuleValidationException>(() =>
            RelationTuple.Establish(schema, "Groups.Group", "g", "friend", "Identity.Client", "m")).BrokenRule);
        Assert.IsType<RelationMustBeDeclaredRule>(Assert.Throws<BuisnessRuleValidationException>(() =>
            RelationTuple.Establish(schema, "Groups.Group", "g", "member", "Identity.User", "m")).BrokenRule);
        Assert.IsType<OnlyAGrantingRelationIsPublicRule>(Assert.Throws<BuisnessRuleValidationException>(() =>
            RelationTuple.Establish(schema, "Groups.Group", "g", "member", "Identity.Client", "*")).BrokenRule);
        Assert.IsType<OnlyAGrantingRelationIsPublicRule>(Assert.Throws<BuisnessRuleValidationException>(() =>
            RelationTuple.Establish(schema, "Docs.Folder", "*", "viewer", "Identity.Client", "p")).BrokenRule);
    }
}
