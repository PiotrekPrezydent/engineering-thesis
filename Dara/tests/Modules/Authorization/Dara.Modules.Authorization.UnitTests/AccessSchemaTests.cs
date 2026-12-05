using Dara.Modules.Authorization.Domain.Access;
using static Dara.Modules.Authorization.UnitTests.TestSchema;

namespace Dara.Modules.Authorization.UnitTests;

public class AccessSchemaTests
{
    [Fact]
    public void TheSchemaOfTheModulesTogetherKnowsTheCallerAndItsRelationsAndPermissions()
    {
        var schema = Create();

        Assert.Equal(Client, schema.CallerType);
        Assert.Equal($"{Client}:act_as", schema.ActAsPermission);
        Assert.True(schema.FindRelation(Folder, "viewer")!.Grantable);
        Assert.Equal($"owner + viewer + parent->{Folder}:read", schema.FindPermission($"{Folder}:read")!.Expression);
        Assert.Equal($"self + account->{User}:manage", schema.FindPermission($"{Client}:act_as")!.Expression);
    }

    [Fact]
    public void ExactlyOneTypeIsTheCaller()
    {
        var none = Resources().Select(r => r with { ActAsPermission = null });

        var error = Assert.Throws<InvalidOperationException>(() => AccessSchema.Create(none));

        Assert.Contains("exactly one resource type is the caller type", error.Message);
    }

    [Fact]
    public void ARelationAloneNeedsCallersAsSubjectsOtherwiseAnArrow()
    {
        var error = Assert.Throws<InvalidOperationException>(() => AccessSchema.Create(WithFolderPermission([Of("parent")])));

        Assert.Contains("point at a permission of them with an arrow", error.Message);
    }

    [Fact]
    public void AnArrowPointsAtAPermissionOfTheSubjectType()
    {
        var error = Assert.Throws<InvalidOperationException>(() => AccessSchema.Create(WithFolderPermission([Arrow("parent", $"{Group}:read")])));

        Assert.Contains("no permission of the subject type", error.Message);
    }

    [Fact]
    public void SelfIsOnlyForTheCallerType()
    {
        var error = Assert.Throws<InvalidOperationException>(() => AccessSchema.Create(WithFolderPermission([Self])));

        Assert.Contains("which only a permission of the caller type has", error.Message);
    }

    [Fact]
    public void AGrantableRelationNeedsManageAccessAndASubjectTypeOfSomeModule()
    {
        var noManage = Resources().Select(r => r.Type != Folder ? r
            : r with { Permissions = r.Permissions.Where(p => p.Code != $"{Folder}:manage_access").ToList() });
        var unknownSubject = Resources().Select(r => r.Type != Group ? r
            : r with { Relations = [.. r.Relations, new SchemaRelation(Group, "bot", "bots.bot", false)] });

        Assert.Contains("no docs.folder:manage_access", Assert.Throws<InvalidOperationException>(() => AccessSchema.Create(noManage)).Message);
        Assert.Contains("no module declares", Assert.Throws<InvalidOperationException>(() => AccessSchema.Create(unknownSubject)).Message);
    }

    private static IEnumerable<SchemaResource> WithFolderPermission(IReadOnlyList<SchemaTerm> terms) =>
        Resources().Select(r => r.Type != Folder ? r : r with { Permissions = [.. r.Permissions, new SchemaPermission($"{Folder}:extra", terms)] });
}
