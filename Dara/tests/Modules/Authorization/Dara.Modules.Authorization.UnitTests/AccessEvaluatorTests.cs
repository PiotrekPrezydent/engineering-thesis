using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Access.Schema;
using static Dara.Modules.Authorization.UnitTests.TestSchema;

namespace Dara.Modules.Authorization.UnitTests;

// account U1 with its panel P1 and its device D1; account U2 with its panel P2 and its device D2; group G owned by D1
// with member D2; folders F1 <- F2 <- F3 (F3 in F2 in F1) owned by D1, D2 views F1
public class AccessEvaluatorTests
{
    private static readonly ResourceRef U1 = User.Ref(Guid.NewGuid()), P1 = Client.Ref(Guid.NewGuid()), D1 = Client.Ref(Guid.NewGuid()),
        U2 = User.Ref(Guid.NewGuid()), P2 = Client.Ref(Guid.NewGuid()), D2 = Client.Ref(Guid.NewGuid()), X = Client.Ref(Guid.NewGuid()),
        G = Group.Ref(Guid.NewGuid()), F1 = Folder.Ref(Guid.NewGuid()), F2 = Folder.Ref(Guid.NewGuid()), F3 = Folder.Ref(Guid.NewGuid());

    private static readonly AccessSchemaStore Schema = CreateStore();

    private static MemoryGraph Graph() => new MemoryGraph()
        .Add(U1, MainPanel, P1)
        .Add(U1, AuthorizedClient, D1)
        .Add(P1, Account, U1)
        .Add(D1, Account, U1)
        .Add(U2, MainPanel, P2)
        .Add(P2, Account, U2)
        .Add(D2, Account, U2)
        .Add(G, Owner, D1)
        .Add(G, Member, D2)
        .Add(F1, Owner, D1)
        .Add(F1, Viewer, D2)
        .Add(F2, Parent, F1)
        .Add(F3, Parent, F2);

    private static Task<AccessDecision> CheckAsync(ResourceRef caller, Permission permission, ResourceRef obj, MemoryGraph? graph = null)
    {
        return new AccessEvaluator(Schema, graph ?? Graph()).CheckAsync(caller.Id, permission, obj.Id);
    }

    [Fact]
    public async Task TheOwnerDeviceManagesTheGroupAndThePanelOfItsAccountActsAsTheDevice()
    {
        var device = await CheckAsync(D1, ManageGroup, G);
        var panel = await CheckAsync(P1, ActAsClient, D1);

        Assert.True(device.Allowed);
        Assert.Equal($"{G}#owner@{D1}", device.Via);
        Assert.True(panel.Allowed);
        Assert.Equal($"{D1}#account@{U1} > {U1}#main_panel@{P1}", panel.Via);

        // the host puts the device in the place of the panel, the panel itself is not in the group
        Assert.False((await CheckAsync(P1, ManageGroup, G)).Allowed);
    }

    [Fact]
    public async Task AMemberSendsMessagesButDoesNotManageAndAStrangerDoesNothing()
    {
        Assert.True((await CheckAsync(D2, SendGroupMessage, G)).Allowed);
        Assert.False((await CheckAsync(D2, ManageGroup, G)).Allowed);
        Assert.False((await CheckAsync(X, GetGroup, G)).Allowed);
    }

    [Fact]
    public async Task ADeviceDoesNotActForTheOtherClientsOfItsAccount()
    {
        // an authorized client reads the account but does not manage it, so it does not stand for the panel
        Assert.True((await CheckAsync(D1, GetUser, U1)).Allowed);
        Assert.False((await CheckAsync(D1, ActAsClient, P1)).Allowed);
        Assert.True((await CheckAsync(D1, ActAsClient, D1)).Allowed);
    }

    [Fact]
    public async Task RightsOfAParentFlowToItsChildren()
    {
        var edit = await CheckAsync(D1, EditFolder, F3);
        var read = await CheckAsync(D2, GetFolder, F3);

        Assert.True(edit.Allowed);
        Assert.Equal($"{F3}#parent@{F2} > {F2}#parent@{F1} > {F1}#owner@{D1}", edit.Via);
        Assert.True(read.Allowed);
        Assert.False((await CheckAsync(D2, EditFolder, F3)).Allowed);
        Assert.False((await CheckAsync(D2, GrantFolderViewer, F1)).Allowed);
    }

    [Fact]
    public async Task ACycleOfParentsEndsDenied()
    {
        var graph = new MemoryGraph().Add(F1, Parent, F2).Add(F2, Parent, F1);

        Assert.False((await CheckAsync(D1, GetFolder, F1, graph)).Allowed);
    }

    [Fact]
    public async Task TheWalkStopsAtTheDepthLimit()
    {
        var folders = Enumerable.Range(0, AccessEvaluator.MaxDepth + 6).Select(_ => Folder.Ref(Guid.NewGuid())).ToList();
        var graph = new MemoryGraph().Add(folders[0], Owner, D1);
        for (var i = 1; i < folders.Count; i++)
            graph.Add(folders[i], Parent, folders[i - 1]);

        Assert.True((await CheckAsync(D1, EditFolder, folders[AccessEvaluator.MaxDepth], graph)).Allowed);
        Assert.False((await CheckAsync(D1, EditFolder, folders[^1], graph)).Allowed);
    }

    [Fact]
    public async Task OneEvaluatorAsksTheGraphOnceForTheSameQuestionOfTheSameCaller()
    {
        var graph = Graph();
        var evaluator = new AccessEvaluator(Schema, graph);

        await evaluator.CheckAsync(D2.Id, GetFolder, F3.Id);
        var queries = graph.Queries;
        var again = await evaluator.CheckAsync(D2.Id, GetFolder, F3.Id);

        Assert.True(again.Allowed);
        Assert.Equal(queries, graph.Queries);
    }

    [Fact]
    public async Task AnUnknownPermissionIsDenied()
    {
        Assert.False((await CheckAsync(D1, new Permission("delete_group"), G)).Allowed);
    }
}
