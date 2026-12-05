using Dara.Modules.Authorization.Domain.Access;
using static Dara.Modules.Authorization.UnitTests.TestSchema;

namespace Dara.Modules.Authorization.UnitTests;

// account U1 with its panel P1 and its device D1; account U2 with its panel P2 and its device D2; group G owned by D1
// with member D2; folders F1 <- F2 <- F3 (F3 in F2 in F1) owned by D1, D2 views F1
public class AccessEvaluatorTests
{
    private const string U1 = "u1", P1 = "p1", D1 = "d1", U2 = "u2", P2 = "p2", D2 = "d2", X = "x", G = "g", F1 = "f1", F2 = "f2", F3 = "f3";

    private static readonly AccessSchema Schema = Create();

    private static MemoryGraph Graph() => new MemoryGraph()
        .Add(User, U1, "main_panel", Client, P1)
        .Add(User, U1, "authorized_client", Client, P1)
        .Add(User, U1, "authorized_client", Client, D1)
        .Add(Client, P1, "account", User, U1)
        .Add(Client, D1, "account", User, U1)
        .Add(User, U2, "main_panel", Client, P2)
        .Add(Client, P2, "account", User, U2)
        .Add(Client, D2, "account", User, U2)
        .Add(Group, G, "owner", Client, D1)
        .Add(Group, G, "member", Client, D2)
        .Add(Folder, F1, "owner", Client, D1)
        .Add(Folder, F1, "viewer", Client, D2)
        .Add(Folder, F2, "parent", Folder, F1)
        .Add(Folder, F3, "parent", Folder, F2);

    private static Task<AccessDecision> CheckAsync(string caller, string permission, string objectId, MemoryGraph? graph = null)
    {
        return new AccessEvaluator(Schema, graph ?? Graph()).CheckAsync(caller, permission, objectId);
    }

    [Fact]
    public async Task TheOwnerDeviceAndThePanelOfItsAccountManageTheGroup()
    {
        var device = await CheckAsync(D1, $"{Group}:manage_access", G);
        var panel = await CheckAsync(P1, $"{Group}:manage_access", G);

        Assert.True(device.Allowed);
        Assert.Equal($"{Group}:{G}#owner@{Client}:{D1}", device.Via);
        Assert.True(panel.Allowed);
        Assert.Contains($"{Client}:act_as", panel.Via);
        Assert.Contains($"{User}:{U1}#main_panel@{Client}:{P1}", panel.Via);
    }

    [Fact]
    public async Task AMemberSendsMessagesButDoesNotManageAndAStrangerDoesNothing()
    {
        Assert.True((await CheckAsync(D2, $"{Group}:send_message", G)).Allowed);
        Assert.True((await CheckAsync(P2, $"{Group}:send_message", G)).Allowed);
        Assert.False((await CheckAsync(D2, $"{Group}:manage_access", G)).Allowed);
        Assert.False((await CheckAsync(X, $"{Group}:read", G)).Allowed);
    }

    [Fact]
    public async Task ADeviceDoesNotActForTheOtherClientsOfItsAccount()
    {
        // an authorized client reads the account but does not manage it, so it does not stand for the panel
        Assert.True((await CheckAsync(D1, $"{User}:read", U1)).Allowed);
        Assert.False((await CheckAsync(D1, $"{Client}:act_as", P1)).Allowed);
        Assert.True((await CheckAsync(P1, $"{Client}:act_as", D1)).Allowed);
    }

    [Fact]
    public async Task RightsOfAParentFlowToItsChildren()
    {
        var edit = await CheckAsync(D1, $"{Folder}:edit", F3);
        var read = await CheckAsync(D2, $"{Folder}:read", F3);

        Assert.True(edit.Allowed);
        Assert.Equal($"{Folder}:{F3}#parent@{Folder}:{F2} > {Folder}:{F2}#parent@{Folder}:{F1} > {Folder}:{F1}#owner@{Client}:{D1}", edit.Via);
        Assert.True(read.Allowed);
        Assert.False((await CheckAsync(D2, $"{Folder}:edit", F3)).Allowed);
        Assert.False((await CheckAsync(D2, $"{Folder}:manage_access", F1)).Allowed);
    }

    [Fact]
    public async Task ACycleOfParentsEndsDenied()
    {
        var graph = new MemoryGraph().Add(Folder, "a", "parent", Folder, "b").Add(Folder, "b", "parent", Folder, "a");

        Assert.False((await CheckAsync(D1, $"{Folder}:read", "a", graph)).Allowed);
    }

    [Fact]
    public async Task TheWalkStopsAtTheDepthLimit()
    {
        var graph = new MemoryGraph().Add(Folder, "0", "owner", Client, D1);
        for (var i = 1; i <= AccessEvaluator.MaxDepth + 5; i++)
            graph.Add(Folder, $"{i}", "parent", Folder, $"{i - 1}");

        Assert.True((await CheckAsync(D1, $"{Folder}:edit", $"{AccessEvaluator.MaxDepth}", graph)).Allowed);
        Assert.False((await CheckAsync(D1, $"{Folder}:edit", $"{AccessEvaluator.MaxDepth + 5}", graph)).Allowed);
    }

    [Fact]
    public async Task OneEvaluatorAsksTheGraphOnceForTheSameQuestionOfTheSameCaller()
    {
        var graph = Graph();
        var evaluator = new AccessEvaluator(Schema, graph);

        await evaluator.CheckAsync(D2, $"{Folder}:read", F3);
        var queries = graph.Queries;
        var again = await evaluator.CheckAsync(D2, $"{Folder}:read", F3);

        Assert.True(again.Allowed);
        Assert.Equal(queries, graph.Queries);
    }

    [Fact]
    public async Task AnUnknownPermissionIsDenied()
    {
        Assert.False((await CheckAsync(D1, $"{Group}:delete", G)).Allowed);
    }
}
