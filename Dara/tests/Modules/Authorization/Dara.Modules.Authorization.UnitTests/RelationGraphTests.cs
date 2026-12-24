using Dara.BuildingBlocks.Infrastructure.AccessControl;
using static Dara.Modules.Authorization.UnitTests.TestGraph;

namespace Dara.Modules.Authorization.UnitTests;

public class RelationGraphTests
{
    private static readonly PermissionName Extra = new("extra");

    [Fact]
    public void ARelationIsGrantableWhenItsResourceHasTheGrantPermission()
    {
        var graph = Create();

        Assert.Equal("grant_folder_viewer", graph.FindGrantPermission("folder", "viewer"));
        Assert.Null(graph.FindGrantPermission("folder", "owner"));
        Assert.Equal(["grant_folder_viewer"], graph.GetGrantPermissions("folder"));
    }

    [Fact]
    public void APermissionUsesOnlyARelationOfItsResource()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Create(folder => folder.AddPermission(Extra, p => p.Relation(Member))));

        Assert.Contains("permission folder.extra uses relation member, which folder does not have", error.Message);
    }

    [Fact]
    public void ATraversePointsAtAPermissionOfTheSubjectType()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Create(folder => folder.AddPermission(Extra, p => p.Traverse(Parent, GetGroup))));

        Assert.Contains("permission folder.extra goes through parent to folder, which has no permission get_group", error.Message);
    }

    [Fact]
    public void ARelationNeedsASubjectTypeOfSomeModule()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Create(folder => folder.AddRelation(new RelationName("bot"), new ResourceType("bot"))));

        Assert.Contains("relation folder#bot allows an unknown resource bot", error.Message);
    }
}
