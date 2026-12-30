using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Integration.AccessControl;
using Dara.Modules.Authorization.Application.Access.Queries.CheckPermission;
using Dara.Modules.Authorization.Application.Access.Queries.LookupResources;
using Dara.Modules.Authorization.Application.RelationTuples.Commands.GrantRelation;
using Dara.Modules.Authorization.Application.RelationTuples.Commands.RevokeRelation;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.GetResourceRelations;
using static Dara.BuildingBlocks.Application.AccessControl.RelationChanges;

namespace Dara.Modules.Authorization.IntegrationTests;

// five accounts and what they share, everything has a name. A panel is the main client of its account.
//
//   Anna   panel, phone, laptop, a lost phone that was revoked
//   Ben, Cleo, Dan, Emil   panel, phone
//
//   Anna's group    owner Anna's phone, members Ben's, Cleo's and Dan's phone; Emil's phone was a member and left
//     Ben's run     author Ben's phone, participant Cleo's phone; Cleo's call belongs to it
//     Emil's run    author Emil's phone, before it left; participant Cleo's phone
//   Ben's group     only its owner, Ben's phone
//   Dan's call      a call of Dan's phone without a run
//
//   Anna's server   readers: the account of Ben
//     Cleo's plugin   readers: the account of Dan; installed on Ben's phone
//   Emil's server   readers: the account of Cleo
//     Emil's plugin
//
// the names of resources, relations and permissions are written out: the clients of the api use them
public sealed class AccessWorld : IAsyncLifetime
{
    public const string
        AnnasPanel = "Anna's panel", AnnasPhone = "Anna's phone", AnnasLaptop = "Anna's laptop", AnnasLostPhone = "Anna's lost phone",
        BensPanel = "Ben's panel", BensPhone = "Ben's phone",
        CleosPanel = "Cleo's panel", CleosPhone = "Cleo's phone",
        DansPanel = "Dan's panel", DansPhone = "Dan's phone",
        EmilsPanel = "Emil's panel", EmilsPhone = "Emil's phone";

    public const string
        Anna = "Anna", Ben = "Ben", Cleo = "Cleo", Dan = "Dan", Emil = "Emil",
        AnnasGroup = "Anna's group", BensGroup = "Ben's group",
        BensRun = "Ben's run", EmilsRun = "Emil's run",
        CleosCall = "Cleo's call", DansCall = "Dan's call",
        AnnasServer = "Anna's server", EmilsServer = "Emil's server",
        CleosPlugin = "Cleo's plugin", EmilsPlugin = "Emil's plugin",
        BensInstallation = "Ben's installation";

    // every client asks in every test of a permission, also the ones that have nothing to do with the object
    public static readonly IReadOnlyList<string> Clients =
    [
        AnnasPanel, AnnasPhone, AnnasLaptop, AnnasLostPhone, BensPanel, BensPhone, CleosPanel, CleosPhone, DansPanel, DansPhone, EmilsPanel, EmilsPhone
    ];

    public static readonly ResourceType User = new("user"), Client = new("client"), Group = new("group"), Member = new("member"),
        AgentRun = new("agent_run"), ToolCall = new("member_tool_call"), Server = new("storage_server"), Plugin = new("plugin"),
        Installation = new("plugin_installation"), Subscriber = new("subscriber");

    private static readonly Dictionary<string, ResourceType> TypesOfObjects = new()
    {
        [Anna] = User,
        [Ben] = User,
        [Cleo] = User,
        [Dan] = User,
        [Emil] = User,
        [AnnasGroup] = Group,
        [BensGroup] = Group,
        [BensRun] = AgentRun,
        [EmilsRun] = AgentRun,
        [CleosCall] = ToolCall,
        [DansCall] = ToolCall,
        [AnnasServer] = Server,
        [EmilsServer] = Server,
        [CleosPlugin] = Plugin,
        [EmilsPlugin] = Plugin,
        [BensInstallation] = Installation
    };

    private static long _lastSequence;

    private readonly Dictionary<string, Guid> _ids = TypesOfObjects.Keys.Concat(Clients).ToDictionary(name => name, _ => Guid.NewGuid());

    public AuthorizationModuleHost Host { get; private set; } = null!;

    public Guid this[string name] => _ids[name];

    public static async Task<AccessWorld> CreateAsync()
    {
        var world = new AccessWorld();
        await world.InitializeAsync();
        return world;
    }

    // a client is asked about as a client; as a member of a group or a subscriber of plugins it is only a subject
    public static ResourceType TypeOf(string name) => TypesOfObjects.GetValueOrDefault(name, Client);

    public string NameOf(Guid id) => _ids.Single(x => x.Value == id).Key;

    public async ValueTask InitializeAsync()
    {
        Host = await AuthorizationModuleHost.StartAsync();

        await ChangeAsync(
        [
            .. Account(Anna, AnnasPanel, AnnasPhone, AnnasLaptop, AnnasLostPhone),
            .. Account(Ben, BensPanel, BensPhone),
            .. Account(Cleo, CleosPanel, CleosPhone),
            .. Account(Dan, DansPanel, DansPhone),
            .. Account(Emil, EmilsPanel, EmilsPhone)
        ]);
        await ChangeAsync(RemoveObject(Client, this[AnnasLostPhone]));

        await ChangeAsync(
            Add(AnnasGroup, "owner", Member, AnnasPhone), Add(AnnasGroup, "member", Member, AnnasPhone),
            Add(AnnasGroup, "member", Member, BensPhone), Add(AnnasGroup, "member", Member, CleosPhone),
            Add(AnnasGroup, "member", Member, DansPhone), Add(AnnasGroup, "member", Member, EmilsPhone),
            Add(BensGroup, "owner", Member, BensPhone), Add(BensGroup, "member", Member, BensPhone));
        await ChangeAsync(
            Add(BensRun, "parent", Group, AnnasGroup), Add(BensRun, "author", Member, BensPhone), Add(BensRun, "participant", Member, CleosPhone),
            Add(EmilsRun, "parent", Group, AnnasGroup), Add(EmilsRun, "author", Member, EmilsPhone), Add(EmilsRun, "participant", Member, CleosPhone),
            Add(CleosCall, "executor", Member, CleosPhone), Add(CleosCall, "parent", AgentRun, BensRun),
            Add(DansCall, "executor", Member, DansPhone));
        await ChangeAsync(Remove(AnnasGroup, "member", Member, EmilsPhone));

        await ChangeAsync(
            Add(AnnasServer, "owner", User, Anna), Add(AnnasServer, "reader", User, Ben),
            Add(EmilsServer, "owner", User, Emil), Add(EmilsServer, "reader", User, Cleo),
            Add(CleosPlugin, "owner", User, Cleo), Add(CleosPlugin, "parent", Server, AnnasServer), Add(CleosPlugin, "reader", User, Dan),
            Add(EmilsPlugin, "owner", User, Emil), Add(EmilsPlugin, "parent", Server, EmilsServer),
            Add(BensInstallation, "subscriber", Subscriber, BensPhone));
    }

    public ValueTask DisposeAsync() => Host.DisposeAsync();

    public RelationChange Add(string obj, string relation, ResourceType subjectType, string subject) =>
        RelationChanges.Add(TypeOf(obj), this[obj], new RelationName(relation), subjectType, this[subject]);

    public RelationChange Remove(string obj, string relation, ResourceType subjectType, string subject) =>
        RelationChanges.Remove(TypeOf(obj), this[obj], new RelationName(relation), subjectType, this[subject]);

    // one event of a module, the graph has to know every relation in it
    public async Task ChangeAsync(params RelationChange[] changes)
    {
        var givenUp = await Host.PublishAsync(EventOf(changes));
        Assert.Equal(0, givenUp);
    }

    // a later one is a later change of its module, whatever the order of publishing
    public static RelationTuplesChangedIntegrationEvent EventOf(params RelationChange[] changes) =>
        new(Guid.NewGuid(), DateTime.UnixEpoch, Interlocked.Increment(ref _lastSequence), changes);

    public Task<bool> MayAsync(string client, string permission, string obj) =>
        Host.QueryAsync<CheckPermissionQuery, bool>(new CheckPermissionQuery(this[client], TypeOf(obj), new PermissionName(permission), this[obj]));

    public async Task<IReadOnlyList<string>> WhoMayAsync(string permission, string obj)
    {
        var allowed = new List<string>();
        foreach (var client in Clients)
        {
            if (await MayAsync(client, permission, obj))
                allowed.Add(client);
        }

        return allowed;
    }

    public async Task<IReadOnlyList<string>> ListAsync(string client, ResourceType resource, string permission)
    {
        var ids = await Host.QueryAsync<LookupResourcesQuery, IReadOnlyList<Guid>>(
            new LookupResourcesQuery(this[client], resource, new PermissionName(permission)));
        return ids.Select(NameOf).Order().ToList();
    }

    public Task GrantAsync(string caller, string obj, string relation, SubjectTypeRef subjectType, string subject) =>
        GrantAsync(caller, TypeOf(obj), this[obj], relation, subjectType, subject);

    public Task GrantAsync(string caller, ResourceType type, Guid objectId, string relation, SubjectTypeRef subjectType, string subject) =>
        Host.ExecuteAsync(new GrantRelationCommand(this[caller], type, objectId, new RelationName(relation), subjectType, this[subject]));

    public Task RevokeAsync(string caller, string obj, string relation, SubjectTypeRef subjectType, string subject) =>
        RevokeAsync(caller, TypeOf(obj), this[obj], relation, subjectType, subject);

    public Task RevokeAsync(string caller, ResourceType type, Guid objectId, string relation, SubjectTypeRef subjectType, string subject) =>
        Host.ExecuteAsync(new RevokeRelationCommand(this[caller], type, objectId, new RelationName(relation), subjectType, this[subject]));

    // who has which relation to the object, as "relation name"
    public async Task<IReadOnlyList<string>> ReadRelationsAsync(string caller, string obj)
    {
        var relations = await ReadRelationsAsync(caller, TypeOf(obj), this[obj]);
        return relations.Select(r => $"{r.Relation} {NameOf(r.SubjectId)}").Order().ToList();
    }

    public Task<List<RelationTupleDto>> ReadRelationsAsync(string caller, ResourceType type, Guid objectId) =>
        Host.QueryAsync<GetResourceRelationsQuery, List<RelationTupleDto>>(new GetResourceRelationsQuery(this[caller], type, objectId));

    // the relations identity publishes when a client of the account registers
    private IEnumerable<RelationChange> Account(string account, string panel, params string[] devices)
    {
        yield return Add(account, "main_panel", Client, panel);
        foreach (var device in devices)
        {
            yield return Add(account, "authorized_client", Client, device);
            yield return Add(device, "controlled_by", User, account);
        }
    }
}
