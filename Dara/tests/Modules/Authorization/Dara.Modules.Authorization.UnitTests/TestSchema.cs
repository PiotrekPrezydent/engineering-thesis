using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Application.Access.Schema;
using static Dara.BuildingBlocks.Infrastructure.AccessControl.PermissionExpression;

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
    public static AccessSchema Create(Action<ResourceDefinition>? extra = null) => AccessSchema.Merge([Identity(), Groups(), Docs(extra)]);

    public static AccessSchemaStore CreateStore()
    {
        var store = new AccessSchemaStore();
        store.Load(Create());
        return store;
    }

    private static AccessSchema Identity() => AccessSchema.Of(
        new ResourceDefinition(Client)
        {
            Relations =
            {
                [Account] = User
            },
            Permissions =
            {
                [ActAsClient] = Self | Account.To(ManageUser),
                [GetClient] = Self | Account.To(GetUser)
            }
        },
        new ResourceDefinition(User)
        {
            Relations =
            {
                [MainPanel] = Client,
                [AuthorizedClient] = Client
            },
            Permissions =
            {
                [GetUser] = MainPanel | AuthorizedClient,
                [ManageUser] = MainPanel
            }
        });

    private static AccessSchema Groups() => AccessSchema.Of(
        new ResourceDefinition(Client),
        new ResourceDefinition(Group)
        {
            Relations =
            {
                [Owner] = Client,
                [Member] = Client
            },
            Permissions =
            {
                [GetGroup] = Owner | Member,
                [SendGroupMessage] = Owner | Member,
                [ManageGroup] = Owner
            }
        });

    // a folder in a folder makes its permissions depend on themselves: the evaluator walks it, the validator reports it
    private static AccessSchema Docs(Action<ResourceDefinition>? extra)
    {
        var folder = new ResourceDefinition(Folder)
        {
            Relations =
            {
                [Owner] = Client,
                [Viewer] = Client,
                [Parent] = Folder
            },
            Permissions =
            {
                [GetFolder] = Owner | Viewer | Parent.To(GetFolder),
                [EditFolder] = Owner | Parent.To(EditFolder),
                [GrantFolderViewer] = Owner
            }
        };
        extra?.Invoke(folder);

        return AccessSchema.Of(new ResourceDefinition(Client), folder);
    }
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
