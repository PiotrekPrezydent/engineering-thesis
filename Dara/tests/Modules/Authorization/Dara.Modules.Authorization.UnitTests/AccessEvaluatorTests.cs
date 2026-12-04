using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.UnitTests;

// account U1 with its panel P1 and its device D1; account U2 with its panel P2 and its device D2; group G owned by D1
// with member D2; folders F1 <- F2 <- F3 (F3 in F2 in F1) owned by D1 and a public folder F4
public class AccessEvaluatorTests
{
    private const string U1 = "u1", P1 = "p1", D1 = "d1", U2 = "u2", P2 = "p2", D2 = "d2", G = "g", F1 = "f1", F2 = "f2", F3 = "f3", F4 = "f4";

    private static readonly CompiledSchema Schema = TestSchema.Compiled();

    private static MemoryGraph Graph() => new MemoryGraph()
        .Add("Identity.User", U1, "mainPanel", "Identity.Client", P1)
        .Add("Identity.Client", P1, "account", "Identity.User", U1)
        .Add("Identity.Client", D1, "account", "Identity.User", U1)
        .Add("Identity.User", U2, "mainPanel", "Identity.Client", P2)
        .Add("Identity.Client", P2, "account", "Identity.User", U2)
        .Add("Identity.Client", D2, "account", "Identity.User", U2)
        .Add("Groups.Group", G, "owner", "Identity.Client", D1)
        .Add("Groups.Group", G, "member", "Identity.Client", D1)
        .Add("Groups.Group", G, "member", "Identity.Client", D2)
        .Add("Docs.Folder", F1, "owner", "Identity.Client", D1)
        .Add("Docs.Folder", F2, "parent", "Docs.Folder", F1)
        .Add("Docs.Folder", F3, "parent", "Docs.Folder", F2)
        .Add("Docs.Folder", F4, "viewer", "Identity.Client", "*");

    private static async Task<AccessDecision> CheckAsync(string caller, string permission, string objectId, MemoryGraph? graph = null,
        params HeldRole[] additional)
    {
        return await new AccessEvaluator(Schema, graph ?? Graph()).CheckPermissionAsync(new CallerAccess(caller, additional), permission, objectId);
    }

    [Fact]
    public async Task TheOwnerDeviceAndThePanelOfItsAccountManageTheGroup()
    {
        var device = await CheckAsync(D1, "groups.group.manage_access", G);
        var panel = await CheckAsync(P1, "groups.group.manage_access", G);

        Assert.True(device.Allowed);
        Assert.EndsWith("> self", device.Via);
        Assert.True(panel.Allowed);
        Assert.EndsWith("#mainPanel@caller", panel.Via);
    }

    [Fact]
    public async Task AMemberSendsMessagesButDoesNotManageAndAStrangerDoesNothing()
    {
        Assert.True((await CheckAsync(D2, "groups.group.send_message", G)).Allowed);
        Assert.True((await CheckAsync(P2, "groups.group.read", G)).Allowed);
        Assert.False((await CheckAsync(D2, "groups.group.manage_access", G)).Allowed);
        Assert.False((await CheckAsync("stranger", "groups.group.read", G)).Allowed);
        Assert.False((await CheckAsync(D1, "groups.group.no_such_permission", G)).Allowed);
    }

    [Fact]
    public async Task AnAdditionalRoleOnTheEntityOrOnEveryEntityOfItsTypeAllows()
    {
        var onGroup = await CheckAsync("stranger", "groups.group.read", G, null, new HeldRole("Groups.Reader", "Groups.Group", G));
        var everywhere = await CheckAsync("stranger", "groups.group.read", "other", null, new HeldRole("Groups.Reader", "Groups.Group", "*"));
        var tooLow = await CheckAsync("stranger", "groups.group.send_message", G, null, new HeldRole("Groups.Reader", "Groups.Group", G));

        Assert.True(onGroup.Allowed);
        Assert.Equal("role Groups.Reader on Groups.Group:g", onGroup.Via);
        Assert.True(everywhere.Allowed);
        Assert.False(tooLow.Allowed);
    }

    [Fact]
    public async Task AnAdditionalRoleOnAnEntityOnTheWayPassesAlongTheRelations()
    {
        // P2 may act as the device D1 (an additional role on the member, one level down) or owns D1 (two levels down)
        var asMember = await CheckAsync(P2, "groups.group.manage_access", G, null, new HeldRole("Identity.ClientActor", "Identity.Client", D1));
        var asClientOwner = await CheckAsync(P2, "groups.group.manage_access", G, null, new HeldRole("Identity.ClientOwner", "Identity.Client", D1));
        var onAnotherDevice = await CheckAsync(P2, "groups.group.manage_access", G, null, new HeldRole("Identity.ClientOwner", "Identity.Client", D2));

        Assert.True(asMember.Allowed);
        Assert.Contains("with role Identity.ClientActor on Identity.Client:d1", asMember.Via);
        Assert.True(asClientOwner.Allowed);
        Assert.False(onAnotherDevice.Allowed);
    }

    [Fact]
    public async Task TheOwnerOfAFolderEditsEveryFolderInItAtAnyDepth()
    {
        Assert.True((await CheckAsync(D1, "docs.folder.edit", F3)).Allowed);
        Assert.True((await CheckAsync(P1, "docs.folder.read", F3)).Allowed);
        Assert.False((await CheckAsync(D2, "docs.folder.read", F3)).Allowed);
        Assert.True((await CheckAsync(D2, "docs.folder.read", F3, null, new HeldRole("Docs.FolderReader", "Docs.Folder", F1))).Allowed);
    }

    [Fact]
    public async Task ACycleOfFoldersEndsTheClosure()
    {
        var graph = Graph().Add("Docs.Folder", F1, "parent", "Docs.Folder", F3);

        Assert.True((await CheckAsync(D1, "docs.folder.edit", F2, graph)).Allowed);
        Assert.False((await CheckAsync(D2, "docs.folder.edit", F2, graph)).Allowed);
    }

    [Fact]
    public async Task EveryCallerReadsAPublicFolderAndNobodyEditsIt()
    {
        Assert.True((await CheckAsync("anyone", "docs.folder.read", F4)).Allowed);
        Assert.False((await CheckAsync("anyone", "docs.folder.edit", F4)).Allowed);
    }

    [Fact]
    public async Task ARoleIsHeldWithEveryRoleAboveIt()
    {
        var evaluator = new AccessEvaluator(Schema, Graph());
        var caller = new CallerAccess(D1, []);

        Assert.True((await evaluator.CheckRoleAsync(caller, "Groups.Reader", G)).Allowed);
        Assert.True((await evaluator.CheckRoleAsync(caller, "Groups.Owner", G)).Allowed);
        Assert.False((await evaluator.CheckRoleAsync(new CallerAccess(D2, []), "Groups.Owner", G)).Allowed);
    }

    [Fact]
    public async Task StepsSharedByThePathsAreReadOnce()
    {
        var graph = Graph();

        var decision = await CheckAsync(P2, "groups.group.manage_access", G, graph);

        // two paths of Groups.Owner share the step to the owners: 1 query for it, 1 for the account, 1 for the grant
        Assert.False(decision.Allowed);
        Assert.Equal(3, graph.Queries);
    }
}
