using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.BuildingBlocks.UnitTests;

// the start-up check of ModuleCompositionRootBase.Initialize on the definition of a test module "test": a folder of
// items with members (users of another module, named by code), an item in a folder and folders in folders
public class ModuleAuthorizationDefinitionTests
{
    private static readonly EntityTypeDefinition Folder = new("test.folder");
    private static readonly EntityTypeDefinition Item = new("test.item");

    private static readonly PermissionDefinition ReadFolder = new("test.folder:read", Folder);
    private static readonly PermissionDefinition ManageFolderAccess = new(Folder.ManageAccessPermissionCode, Folder);
    private static readonly PermissionDefinition Read = new("test.item:read", Item);
    private static readonly PermissionDefinition Edit = new("test.item:edit", Item);

    private static readonly RoleDefinition FolderReader = new("test.folder#reader", Folder, [ReadFolder]);
    private static readonly RoleDefinition FolderOwner = new("test.folder#owner", Folder, [ManageFolderAccess])
    {
        Subordinates = [FolderReader],
        ManageableRoleCodes = ["test.folder#owner", "test.folder#reader"]
    };
    private static readonly RoleDefinition Viewer = new("test.item#viewer", Item, [Read]);
    private static readonly RoleDefinition Editor = new("test.item#editor", Item, [Edit]) { Subordinates = [Viewer] };
    // a carrier: no permission of its own, it only carries the access of the folder owner along the relations
    private static readonly RoleDefinition FolderKeeper = new("test.folder#keeper", Folder, []);

    // users of another module: the type and its role by code
    private static readonly RelationDefinition Member = new("member", Folder, "other.user")
    {
        Passes = [new RolePass("other.user#actor", FolderReader)],
        IsManageable = true
    };
    private static readonly RelationDefinition Owner = new("owner", Folder, "other.user") { Passes = [new RolePass("other.user#actor", FolderOwner)] };
    private static readonly RelationDefinition Parent = new("parent", Folder, Folder) { Passes = [new RolePass(FolderReader, FolderReader)] };
    private static readonly RelationDefinition InFolder = new("in_folder", Item, Folder)
    {
        Passes = [new RolePass(FolderOwner, Editor), new RolePass(FolderReader, Viewer)]
    };

    private static TestDefinition Valid() => new(
        [Folder, Item],
        [ReadFolder, ManageFolderAccess, Read, Edit],
        [FolderOwner, FolderReader, Editor, Viewer, FolderKeeper],
        [Member, Owner, Parent, InFolder]);

    private static string ErrorOf(TestDefinition definition)
    {
        return Assert.Throws<InvalidOperationException>(() => ModuleAuthorizationDefinitionValidator.Validate("Test", definition)).Message;
    }

    [Fact]
    public void AValidDefinitionPassesAndARoleHasThePermissionsOfItsSubordinates()
    {
        ModuleAuthorizationDefinitionValidator.Validate("Test", Valid());

        Assert.Equal(["test.folder:manage_access", "test.folder:read"], FolderOwner.AllPermissions().Select(p => p.Code).Order(StringComparer.Ordinal));
        Assert.Empty(FolderKeeper.AllPermissions());
        Assert.True(Member.IsManageable);
        Assert.Equal("other.user", Owner.SubjectTypeCode);
        Assert.Equal("test.folder#reader", Parent.Passes.Single().OnSubjectCode);
    }

    [Fact]
    public void TheCodesFollowTheFormatsOfAccessCodes()
    {
        Assert.Equal("test.folder:manage_access", Folder.ManageAccessPermissionCode);
        Assert.True(ManageFolderAccess.ManagesAccess);
        Assert.False(ReadFolder.ManagesAccess);
        Assert.Equal("plugins.plugin_collection", AccessCodes.ResourceType("plugins", "plugin_collection"));
        Assert.Equal("plugins.plugin_collection:add_plugin", AccessCodes.Permission("plugins.plugin_collection", "add_plugin"));
        Assert.Equal("plugins.plugin_collection#owner", AccessCodes.Role("plugins.plugin_collection", "owner"));
        Assert.Equal("groups.group:42", AccessCodes.Object("groups.group", "42"));
    }

    [Fact]
    public void ARelationAndATypeBuildTheirEventsWithTextIds()
    {
        var folder = Guid.NewGuid();
        var person = Guid.NewGuid();
        var now = DateTime.UtcNow;

        var established = Member.Established(folder, person, now);
        var removed = Member.Removed(folder, person, now);
        var everyone = Member.Established(EntityIds.Of(folder), EntityIds.All, now);
        var gone = Folder.Removed(folder, now);

        Assert.Equal(("test.folder", folder.ToString("D"), "member", "other.user", person.ToString("D")),
            (established.ObjectType, established.ObjectId, established.Relation, established.SubjectType, established.SubjectId));
        Assert.Equal((established.ObjectId, established.SubjectId), (removed.ObjectId, removed.SubjectId));
        Assert.Equal("*", everyone.SubjectId);
        Assert.Equal(("test.folder", folder.ToString("D")), (gone.EntityType, gone.EntityId));
    }

    [Fact]
    public void BadCodesAndPermissionsStopTheModule()
    {
        var definition = Valid() with
        {
            Types = [.. Valid().Types, new EntityTypeDefinition("other.thing"), new EntityTypeDefinition("test.Deep")],
            Permissions = [.. Valid().Permissions, new PermissionDefinition("test.item.edit", Item), new PermissionDefinition("test.item:lonely", Item)],
            Roles = [.. Valid().Roles, new RoleDefinition("Test.Viewer", Item, [Read])]
        };

        var error = ErrorOf(definition);

        Assert.Contains("type other.thing is not test.<resource>", error);
        Assert.Contains("type test.Deep is not test.<resource>", error);
        Assert.Contains("permission test.item.edit is not test.item:<action>", error);
        Assert.Contains("role Test.Viewer is not test.item#<relation>", error);
        Assert.Contains("permissions that no role allows: test.item.edit, test.item:lonely", error);
    }

    [Fact]
    public void RolesAcrossTypesCyclesAndManagersWithoutAccessStopTheModule()
    {
        var first = new RoleDefinition("test.item#first", Item, [Read]);
        var second = new RoleDefinition("test.item#second", Item, [Read]) { Subordinates = [first] };
        first = first with { Subordinates = [second] };
        var definition = Valid() with
        {
            Roles =
            [
                .. Valid().Roles, first, second,
                new RoleDefinition("test.item#mixed", Item, [ReadFolder]) { Subordinates = [FolderReader] },
                new RoleDefinition("test.item#sharer", Item, [Read]) { ManageableRoleCodes = ["test.item#viewer", "test.folder#reader"] },
                new RoleDefinition("test.item#itself", Item, [Read]) { HeldBySelf = true }
            ]
        };

        var error = ErrorOf(definition);

        Assert.Contains("role test.item#first is its own subordinate", error);
        Assert.Contains("role test.item#mixed of type test.item allows permissions of another type: test.folder:read", error);
        Assert.Contains("role test.item#mixed of type test.item has subordinate test.folder#reader of type test.folder", error);
        Assert.Contains("role test.item#sharer of type test.item manages role test.folder#reader of type test.folder", error);
        Assert.Contains("role test.item#sharer manages roles without test.item:manage_access", error);
        Assert.Contains("role test.item#itself is held by itself, which only a role of the caller type is", error);
    }

    [Fact]
    public void BadRelationsStopTheModule()
    {
        var definition = Valid() with
        {
            Relations =
            [
                .. Valid().Relations,
                new RelationDefinition("badName", Item, Folder) { Grants = [Viewer] },
                new RelationDefinition("member", Folder, "other.user") { Grants = [FolderReader] },
                new RelationDefinition("ghost", Item, "test.ghost") { Grants = [Viewer] },
                new RelationDefinition("deep", Item, "other.deep.user") { Grants = [Viewer] },
                new RelationDefinition("empty", Item, "other.user"),
                new RelationDefinition("wrong_grant", Item, "other.user") { Grants = [FolderReader] },
                new RelationDefinition("wrong_pass", Item, Folder) { Passes = [new RolePass(Viewer, Editor)] },
                new RelationDefinition("wrong_foreign_pass", Item, "other.user") { Passes = [new RolePass("elsewhere.user#actor", Editor)] },
                new RelationDefinition("child", Folder, Folder) { Passes = [new RolePass(FolderOwner, FolderReader)] }
            ]
        };

        var error = ErrorOf(definition);

        Assert.Contains("relation test.item#badName is not named in snake case", error);
        Assert.Contains("relation test.folder#member is declared more than once", error);
        Assert.Contains("relation test.item#ghost has subject type test.ghost the module does not declare", error);
        Assert.Contains("relation test.item#deep has subject type other.deep.user, which is no type code <module>.<resource> of another module", error);
        Assert.Contains("relation test.item#empty gives no role", error);
        Assert.Contains("relation test.item#wrong_grant grants test.folder#reader, no declared role of test.item", error);
        Assert.Contains("relation test.item#wrong_pass passes test.item#viewer, no declared role of its subject type test.folder", error);
        Assert.Contains("relation test.item#wrong_foreign_pass passes elsewhere.user#actor, no role code other.user#<relation> of its subject type", error);
        Assert.Contains("relation test.folder#child joins a type to itself, so it passes a role only to itself", error);
    }

    [Fact]
    public void ADefinitionOfAnotherModuleStopsTheModule()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ModuleAuthorizationDefinitionValidator.Validate("Other", Valid())).Message;

        Assert.Contains("the definition names module test", error);
    }

    private sealed record TestDefinition(
        IReadOnlyList<EntityTypeDefinition> Types,
        IReadOnlyList<PermissionDefinition> Permissions,
        IReadOnlyList<RoleDefinition> Roles,
        IReadOnlyList<RelationDefinition> Relations) : IModuleAuthorizationDefinition
    {
        public string ModuleName => "test";
        public IEnumerable<EntityTypeDefinition> GetEntityTypes() => Types;
        public IEnumerable<PermissionDefinition> GetPermissions() => Permissions;
        public IEnumerable<RoleDefinition> GetRoles() => Roles;
        public IEnumerable<RelationDefinition> GetRelations() => Relations;
    }
}
