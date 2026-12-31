using Dara.BuildingBlocks.Application.AccessControl;
using Dara.Modules.Authorization.Infrastructure.RelationGraphs;
using static Dara.Modules.Authorization.UnitTests.TestGraph;

namespace Dara.Modules.Authorization.UnitTests;

// a host with a wrong graph does not start; the error names the place of the mistake
public class RelationGraphTests
{
    private static readonly RelationName Unknown = new("unknown_relation");
    private static readonly ResourceType UnknownResource = new("unknown_resource");
    private static readonly PermissionName Other = new("other"), UnknownPermission = new("unknown_permission");

    [Fact]
    public void RelationIsGrantableWhenItsResourceHasTheGrantPermission()
    {
        var graph = Create();

        Assert.Equal("grant_folder_viewer", graph.FindGrantPermission("folder", "viewer"));
        Assert.Null(graph.FindGrantPermission("folder", "owner"));
        Assert.Equal(["grant_folder_viewer"], graph.GetGrantPermissions("folder"));
    }

    [Fact]
    public void GrantPermissionNamesARelationOfItsResource() =>
        AssertRefused(folder => folder.AddPermission(new("grant_folder_viewers"), p => p.Relation(Owner)), "folder", "grant_folder_viewers");

    [Fact]
    public void PermissionUsesOnlyARelationOfItsResource() =>
        AssertRefused(folder => folder.AddPermission(Extra, p => p.Relation(Member)), "folder", "extra", "member");

    [Fact]
    public void PermissionUsesOnlyAPermissionOfItsResource() =>
        AssertRefused(folder => folder.AddPermission(Extra, p => p.Permission(GetGroup)), "folder", "extra", "get_group");

    [Fact]
    public void MistakeInsideACombinedRuleIsFound() =>
        AssertRefused(folder => folder.AddPermission(Extra, p => p.AnyOf(p.Relation(Owner), p.Except(p.Relation(Viewer), p.Relation(Unknown)))),
            "folder", "extra", "unknown_relation");

    [Fact]
    public void TraverseGoesThroughARelationOfTheResource() =>
        AssertRefused(folder => folder.AddPermission(Extra, p => p.Traverse(Unknown, GetFolder)), "folder", "extra", "unknown_relation");

    [Fact]
    public void TraversePointsAtAPermissionOfTheSubjectType() =>
        AssertRefused(folder => folder.AddPermission(Extra, p => p.Traverse(Parent, GetGroup)), "folder", "extra", "parent", "get_group");

    [Fact]
    public void TraversePointsAtARelationOfTheSubjectType() =>
        AssertRefused(folder => folder.AddPermission(Extra, p => p.Traverse(Parent, Member)), "folder", "extra", "parent", "member");

    [Fact]
    public void RelationNeedsASubjectTypeOfSomeModule() =>
        AssertRefused(folder => folder.AddRelation(Editor, UnknownResource), "folder", "editor", "unknown_resource");

    [Fact]
    public void SubjectSetNeedsARelationOfItsResource() =>
        AssertRefused(folder => folder.AddRelation(Editor, SubjectTypeRef.Userset(Group, Unknown)), "folder", "editor", "group", "unknown_relation");

    [Fact]
    public void RelationNeedsASubject() =>
        AssertRefused(folder => folder.AddRelation(Editor), "folder", "editor");

    [Fact]
    public void CombinedRuleNeedsARule()
    {
        AssertRefused(folder => folder.AddPermission(Extra, p => p.AnyOf()), "folder", "extra");
        AssertRefused(folder => folder.AddPermission(Extra, p => p.AllOf()), "folder", "extra");
    }

    [Fact]
    public void PermissionsOfAResourceDoNotDependOnEachOtherInACircle() =>
        AssertRefused(folder => folder.AddPermission(Extra, p => p.Permission(Other)).AddPermission(Other, p => p.Permission(Extra)),
            "folder", "extra", "other");

    [Fact]
    public void AllMistakesAreReportedAtOnce() =>
        AssertRefused(folder => folder
            .AddRelation(Editor, UnknownResource)
            .AddPermission(Extra, p => p.Relation(Unknown))
            .AddPermission(Other, p => p.Permission(UnknownPermission)), "unknown_resource", "unknown_relation", "unknown_permission");

    [Fact]
    public void NameIsDefinedOnce()
    {
        var builder = new RelationGraphBuilder();
        var folder = builder.DefineResource(Folder).AddRelation(Owner, Folder).AddPermission(GetFolder, p => p.Relation(Owner));

        Assert.Throws<InvalidOperationException>(() => builder.DefineResource(Folder));
        Assert.Throws<InvalidOperationException>(() => folder.AddRelation(Owner, Folder));
        Assert.Throws<InvalidOperationException>(() => folder.AddPermission(GetFolder, p => p.Relation(Owner)));
    }

    [Fact]
    public void ResourceOfAModuleThatStartsTooLateIsRefused()
    {
        var builder = new RelationGraphBuilder();
        builder.DefineResource(Folder).AddRelation(Owner, Folder);
        builder.Build();

        Assert.Throws<InvalidOperationException>(() => builder.DefineResource(Group));
    }

    private static void AssertRefused(Action<IResourceSchemaBuilder> mistake, params string[] names)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Create(mistake));

        Assert.All(names, name => Assert.Contains(name, error.Message));
    }
}
