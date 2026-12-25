using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Domain.RelationTuples;
using static Dara.Modules.Authorization.UnitTests.TestGraph;

namespace Dara.Modules.Authorization.UnitTests;

// account U1 with its panel P1 and its device D1; account U2 with its panel P2 and its device D2; group G owned by D1
// with member D2; folders F1 <- F2 <- F3 (F3 in F2 in F1) owned by D1, D2 views F1
public class AccessEvaluatorTests
{
    private static readonly SubjectReference U1 = New(User), P1 = New(Client), D1 = New(Client),
        U2 = New(User), P2 = New(Client), D2 = New(Client), X = New(Client),
        G = New(Group), F1 = New(Folder), F2 = New(Folder), F3 = New(Folder);

    private static readonly RelationGraph Graph = Create();

    private static SubjectReference New(ResourceType type) => new(type.Value, Guid.NewGuid());

    private static MemoryTuples Tuples() => new MemoryTuples()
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

    private static Task<AccessDecision> CheckAsync(SubjectReference caller, PermissionName permission, SubjectReference obj,
        MemoryTuples? tuples = null, RelationGraph? graph = null)
    {
        return CheckAsync(new AccessEvaluator(graph ?? Graph, tuples ?? Tuples()), caller, permission, obj);
    }

    private static Task<AccessDecision> CheckAsync(AccessEvaluator evaluator, SubjectReference caller, PermissionName permission, SubjectReference obj)
    {
        return evaluator.CheckAsync(caller.Id, obj.Type, permission.Value, obj.Id, TestContext.Current.CancellationToken);
    }

    // folders one in another, the first one is the highest and D1 owns it
    private static (MemoryTuples Tuples, List<SubjectReference> Folders) Chain(int count)
    {
        var folders = Enumerable.Range(0, count).Select(_ => New(Folder)).ToList();
        var tuples = new MemoryTuples().Add(folders[0], Owner, D1);
        for (var i = 1; i < count; i++)
            tuples.Add(folders[i], Parent, folders[i - 1]);

        return (tuples, folders);
    }

    [Fact]
    public async Task OwnerDeviceManagesTheGroupAndThePanelOfItsAccountActsAsTheDevice()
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
    public async Task MemberSendsMessagesButDoesNotManageAndAStrangerDoesNothing()
    {
        Assert.True((await CheckAsync(D2, SendGroupMessage, G)).Allowed);
        Assert.False((await CheckAsync(D2, ManageGroup, G)).Allowed);
        Assert.False((await CheckAsync(X, GetGroup, G)).Allowed);
    }

    [Fact]
    public async Task DeviceDoesNotActForTheOtherClientsOfItsAccount()
    {
        // an authorized client reads the account but does not manage it, so it does not stand for the panel
        Assert.True((await CheckAsync(D1, GetUser, U1)).Allowed);
        Assert.False((await CheckAsync(D1, ActAsClient, P1)).Allowed);
    }

    [Fact]
    public async Task ClientActsForItselfWithoutATuple()
    {
        var itself = await CheckAsync(D1, ActAsClient, D1, new MemoryTuples());

        Assert.True(itself.Allowed);
        Assert.Equal($"{D1}", itself.Via);
        Assert.False((await CheckAsync(X, ActAsClient, D1, new MemoryTuples())).Allowed);
    }

    [Fact]
    public async Task PanelOfAnotherAccountDoesNotActForTheDevice()
    {
        Assert.False((await CheckAsync(P2, ActAsClient, D1)).Allowed);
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
    public async Task CycleOfParentsEndsDenied()
    {
        var tuples = new MemoryTuples().Add(F1, Parent, F2).Add(F2, Parent, F1);

        Assert.False((await CheckAsync(D1, GetFolder, F1, tuples)).Allowed);
    }

    [Fact]
    public async Task RightsReachTheDepthLimitAndNotOneFolderFurther()
    {
        var (tuples, folders) = Chain(AccessEvaluator.MaxDepth + 2);

        Assert.True((await CheckAsync(D1, EditFolder, folders[AccessEvaluator.MaxDepth], tuples)).Allowed);
        Assert.False((await CheckAsync(D1, EditFolder, folders[AccessEvaluator.MaxDepth + 1], tuples)).Allowed);
    }

    [Fact]
    public async Task DenialInsideACycleDoesNotCloseAFolderThatIsOpenAnotherWay()
    {
        // F1 is in F2 and in F3, F2 is in F1; the walk from F1 meets F1 again under F2 before it finds the owner of F3
        var evaluator = new AccessEvaluator(Graph, new MemoryTuples()
            .Add(F1, Parent, F2).Add(F1, Parent, F3).Add(F2, Parent, F1).Add(F3, Owner, D1));

        Assert.True((await CheckAsync(evaluator, D1, EditFolder, F1)).Allowed);
        Assert.True((await CheckAsync(evaluator, D1, EditFolder, F2)).Allowed);
    }

    [Fact]
    public async Task SubjectSetGivesTheRelationToEverybodyInIt()
    {
        var graph = Create(folder => folder.AddRelation(Editor, SubjectTypeRef.Userset(Group, Member)).AddPermission(Extra, p => p.Relation(Editor)));
        var tuples = Tuples().Add(F1, Editor, G with { Relation = Member.Value });

        Assert.True((await CheckAsync(D2, Extra, F1, tuples, graph)).Allowed);
        // the owner of the group is not one of its members
        Assert.False((await CheckAsync(D1, Extra, F1, tuples, graph)).Allowed);
    }

    [Fact]
    public async Task TupleTheGraphDoesNotAllowGivesNothing()
    {
        // only a client may view a folder
        var tuples = new MemoryTuples().Add(F1, Viewer, new SubjectReference(User.Value, D1.Id));

        Assert.False((await CheckAsync(D1, GetFolder, F1, tuples)).Allowed);
    }

    [Fact]
    public async Task AllOfNeedsEveryRule()
    {
        var graph = Create(folder => folder.AddPermission(Extra, p => p.AllOf(p.Relation(Owner), p.Relation(Viewer))));
        var tuples = new MemoryTuples().Add(F1, Owner, D1).Add(F1, Viewer, D1).Add(F1, Viewer, D2).Add(F1, Owner, X);

        Assert.True((await CheckAsync(D1, Extra, F1, tuples, graph)).Allowed);
        Assert.False((await CheckAsync(D2, Extra, F1, tuples, graph)).Allowed);
        Assert.False((await CheckAsync(X, Extra, F1, tuples, graph)).Allowed);
    }

    [Fact]
    public async Task ExceptRefusesTheExcludedCaller()
    {
        var graph = Create(folder => folder.AddPermission(Extra, p => p.Except(p.Relation(Viewer), p.Traverse(Parent, EditFolder))));
        var tuples = new MemoryTuples().Add(F2, Parent, F1).Add(F1, Owner, D1).Add(F2, Viewer, D1).Add(F2, Viewer, D2);

        Assert.True((await CheckAsync(D2, Extra, F2, tuples, graph)).Allowed);
        Assert.False((await CheckAsync(D1, Extra, F2, tuples, graph)).Allowed);
    }

    [Fact]
    public async Task ExceptRefusesWhenTheWalkIsTooDeepToKnow()
    {
        var graph = Create(folder => folder.AddPermission(Extra, p => p.Except(p.Relation(Viewer), p.Traverse(Parent, EditFolder))));
        var (tuples, folders) = Chain(AccessEvaluator.MaxDepth + 6);
        tuples.Add(folders[^1], Viewer, D1);

        Assert.False((await CheckAsync(D1, Extra, folders[^1], tuples, graph)).Allowed);
    }

    [Fact]
    public async Task AnswerForOneCallerIsNotGivenToAnother()
    {
        var evaluator = new AccessEvaluator(Graph, Tuples());

        Assert.True((await CheckAsync(evaluator, D1, EditFolder, F3)).Allowed);
        Assert.False((await CheckAsync(evaluator, D2, EditFolder, F3)).Allowed);
        Assert.True((await CheckAsync(evaluator, D1, EditFolder, F3)).Allowed);
    }

    [Fact]
    public async Task ListOfManyObjectsCostsAsManyQueriesAsAListOfOne()
    {
        var one = Tuples();
        var many = Tuples();
        var folders = Enumerable.Range(0, 30).Select(_ => New(Folder)).ToList();
        foreach (var folder in folders)
            many.Add(folder, Parent, F2);

        var ofOne = await FilterAsync(one, F3);
        var ofMany = await FilterAsync(many, [F3, .. folders]);

        Assert.Equal([F3.Id], ofOne);
        Assert.Equal([F3.Id, .. folders.Select(f => f.Id)], ofMany);
        Assert.Equal(one.Queries, many.Queries);

        static Task<IReadOnlyList<Guid>> FilterAsync(MemoryTuples tuples, params SubjectReference[] objects) =>
            new AccessEvaluator(Graph, tuples).FilterAsync(D2.Id, Folder.Value, GetFolder.Value, objects.Select(o => o.Id).ToList(),
                TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task OneEvaluatorReadsTheTuplesOnceForTheSameQuestionOfTheSameCaller()
    {
        var tuples = Tuples();
        var evaluator = new AccessEvaluator(Graph, tuples);

        await CheckAsync(evaluator, D2, GetFolder, F3);
        var queries = tuples.Queries;
        var again = await CheckAsync(evaluator, D2, GetFolder, F3);

        Assert.True(again.Allowed);
        Assert.Equal(queries, tuples.Queries);
    }

    [Fact]
    public async Task UnknownPermissionIsDenied()
    {
        Assert.False((await CheckAsync(D1, new PermissionName("delete_group"), G)).Allowed);
    }
}
