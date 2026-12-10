using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using static Dara.Modules.Authorization.UnitTests.TestSchema;

namespace Dara.Modules.Authorization.UnitTests;

public class AccessSchemaTests
{
    private static readonly Permission Extra = new("extra_folder");

    [Fact]
    public void TheSchemaOfTheModulesTogetherKnowsItsRelationsAndPermissions()
    {
        var store = CreateStore();

        Assert.Equal([Client, User, Group, Folder], store.Schema.Resources.Select(r => r.Resource));
        Assert.Equal(Folder, store.FindPermission(GetFolder)!.Value.Resource);
        Assert.True(store.IsRelationDeclared(Folder.Name, Viewer.Name, Client.Name));
        Assert.False(store.IsRelationDeclared(Folder.Name, Viewer.Name, User.Name));
        Assert.Equal(GetFolder, store.FindReadPermission(Folder.Name));
    }

    [Fact]
    public void ARelationIsGrantableWhenItsResourceHasTheGrantPermission()
    {
        var store = CreateStore();

        Assert.Equal(GrantFolderViewer, store.FindGrantPermission(Folder.Name, Viewer.Name));
        Assert.Null(store.FindGrantPermission(Folder.Name, Owner.Name));
        Assert.Equal([GrantFolderViewer], store.GetGrantPermissions(Folder.Name));
    }

    [Fact]
    public void APermissionUsesOnlyARelationOfItsResource()
    {
        var errors = AccessSchemaValidator.Validate(Create(folder => folder.HasPermission(Extra, p => p.Relation(Member))));

        Assert.Contains("permission extra_folder uses a relation member folder does not have", errors);
    }

    [Fact]
    public void AnArrowPointsAtAPermissionOfTheSubjectType()
    {
        var errors = AccessSchemaValidator.Validate(Create(folder => folder.HasPermission(Extra, p => p.Through(Parent, GetGroup))));

        Assert.Contains("permission extra_folder goes through parent to folder, which has no permission get_group", errors);
    }

    [Fact]
    public void ARelationNeedsASubjectTypeOfSomeModule()
    {
        var errors = AccessSchemaValidator.Validate(Create(folder => folder.HasRelation(new Relation("bot"), r => r.AllowsSubject(new Resource("bot")))));

        Assert.Contains("relation folder#bot allows an unknown resource bot", errors);
    }
}
