using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Access.Schema;

namespace Dara.Modules.Authorization.UnitTests;

// a small server like Dara, one graph: clients of accounts (identity), groups whose members are clients (groups),
// folders in folders owned by clients with viewers granted through the api (docs)
internal static class TestSchema
{
    public static readonly Resource Client = new("client"), User = new("user"), Group = new("group"), Folder = new("folder");

    public static readonly Relation Account = new("account"), MainPanel = new("main_panel"), AuthorizedClient = new("authorized_client"),
        Owner = new("owner"), Member = new("member"), Viewer = new("viewer"), Parent = new("parent");

    public static readonly Permission ActAsClient = new("act_as_client"), GetClient = new("get_client"),
        GetUser = new("get_user"), ManageUser = new("manage_user"),
        GetGroup = new("get_group"), SendGroupMessage = new("send_group_message"), ManageGroup = new("manage_group"),
        GetFolder = new("get_folder"), EditFolder = new("edit_folder"), GrantFolderViewer = new("grant_folder_viewer");

    // extra adds to the folders what a test needs
    public static AccessSchema Create(Action<ResourceSchema.Builder>? extra = null) => AccessSchema.Merge([Identity(), Groups(), Docs(extra)]);

    public static AccessSchemaStore CreateStore()
    {
        var store = new AccessSchemaStore();
        store.Load(Create());
        return store;
    }

    private static AccessSchema Identity() => new AccessSchema.Builder()
        .HasResource(Client, client => client
            .HasRelation(Account, r => r.AllowsSubject(User))
            .HasPermission(ActAsClient, p => p.Self().Through(Account, ManageUser))
            .HasPermission(GetClient, p => p.Self().Through(Account, GetUser)))
        .HasResource(User, user => user
            .HasRelation(MainPanel, r => r.AllowsSubject(Client))
            .HasRelation(AuthorizedClient, r => r.AllowsSubject(Client))
            .HasPermission(GetUser, p => p.Relation(MainPanel).Relation(AuthorizedClient))
            .HasPermission(ManageUser, p => p.Relation(MainPanel)))
        .Build();

    private static AccessSchema Groups() => new AccessSchema.Builder()
        .HasResource(Client)
        .HasResource(Group, group => group
            .HasRelation(Owner, r => r.AllowsSubject(Client))
            .HasRelation(Member, r => r.AllowsSubject(Client))
            .HasPermission(GetGroup, p => p.Relation(Owner).Relation(Member))
            .HasPermission(SendGroupMessage, p => p.Relation(Owner).Relation(Member))
            .HasPermission(ManageGroup, p => p.Relation(Owner)))
        .Build();

    // a folder in a folder makes its permissions depend on themselves: the evaluator walks it, the validator reports it
    private static AccessSchema Docs(Action<ResourceSchema.Builder>? extra) => new AccessSchema.Builder()
        .HasResource(Client)
        .HasResource(Folder, folder =>
        {
            folder
                .HasRelation(Owner, r => r.AllowsSubject(Client))
                .HasRelation(Viewer, r => r.AllowsSubject(Client))
                .HasRelation(Parent, r => r.AllowsSubject(Folder))
                .HasPermission(GetFolder, p => p.Relation(Owner).Relation(Viewer).Through(Parent, GetFolder))
                .HasPermission(EditFolder, p => p.Relation(Owner).Through(Parent, EditFolder))
                .HasPermission(GrantFolderViewer, p => p.Relation(Owner));
            extra?.Invoke(folder);
        })
        .Build();
}

// the relation tuples of a test in memory
internal sealed class MemoryGraph : IRelationGraph
{
    private readonly List<(ResourceRef Object, Relation Relation, RelationSubject Subject)> _tuples = [];

    public int Queries { get; private set; }

    public MemoryGraph Add(ResourceRef obj, Relation relation, ResourceRef subject)
    {
        _tuples.Add((obj, relation, new RelationSubject(subject)));
        return this;
    }

    public Task<ILookup<Guid, RelationSubject>> GetSubjectsAsync(Resource resource, Relation relation, IReadOnlyCollection<Guid> objectIds,
        CancellationToken cancellationToken = default)
    {
        Queries++;
        return Task.FromResult(_tuples
            .Where(t => t.Object.Resource == resource && t.Relation == relation && objectIds.Contains(t.Object.Id))
            .ToLookup(t => t.Object.Id, t => t.Subject));
    }

    public Task<IReadOnlyList<Guid>> GetObjectIdsAsync(Resource resource, CancellationToken cancellationToken = default)
    {
        Queries++;
        IReadOnlyList<Guid> ids = _tuples.Where(t => t.Object.Resource == resource).Select(t => t.Object.Id).Distinct().ToList();
        return Task.FromResult(ids);
    }
}
