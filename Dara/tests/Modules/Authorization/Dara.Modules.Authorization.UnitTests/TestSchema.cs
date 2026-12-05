using Dara.Modules.Authorization.Domain.Access;

namespace Dara.Modules.Authorization.UnitTests;

// a small server like Dara, one graph: clients of accounts (identity), groups whose members are clients (groups),
// folders in folders owned by clients with viewers granted through the api (docs)
internal static class TestSchema
{
    public const string Client = "identity.client", User = "identity.user", Group = "groups.group", Folder = "docs.folder";

    public static List<SchemaResource> Resources() =>
    [
        new(Client, "identity",
            [new SchemaRelation(Client, "account", User, false)],
            [
                new SchemaPermission($"{Client}:act_as", [Self, Arrow("account", $"{User}:manage")]),
                new SchemaPermission($"{Client}:read", [Self, Arrow("account", $"{User}:read")])
            ],
            ActAsPermission: $"{Client}:act_as"),
        new(User, "identity",
            [new SchemaRelation(User, "main_panel", Client, false), new SchemaRelation(User, "authorized_client", Client, false)],
            [
                new SchemaPermission($"{User}:read", [Of("main_panel"), Of("authorized_client")]),
                new SchemaPermission($"{User}:manage", [Of("main_panel")])
            ]),
        new(Group, "groups",
            [new SchemaRelation(Group, "owner", Client, false), new SchemaRelation(Group, "member", Client, false)],
            [
                new SchemaPermission($"{Group}:read", [Of("owner"), Of("member")]),
                new SchemaPermission($"{Group}:send_message", [Of("owner"), Of("member")]),
                new SchemaPermission($"{Group}:manage_access", [Of("owner")])
            ]),
        new(Folder, "docs",
            [
                new SchemaRelation(Folder, "owner", Client, false),
                new SchemaRelation(Folder, "viewer", Client, true),
                new SchemaRelation(Folder, "parent", Folder, false)
            ],
            [
                new SchemaPermission($"{Folder}:read", [Of("owner"), Of("viewer"), Arrow("parent", $"{Folder}:read")]),
                new SchemaPermission($"{Folder}:edit", [Of("owner"), Arrow("parent", $"{Folder}:edit")]),
                new SchemaPermission($"{Folder}:manage_access", [Of("owner")])
            ])
    ];

    public static AccessSchema Create() => AccessSchema.Create(Resources());

    public static readonly SchemaTerm Self = new(null, null);

    public static SchemaTerm Of(string relation) => new(relation, null);

    public static SchemaTerm Arrow(string relation, string permission) => new(relation, permission);
}

// the relation tuples of a test in memory
internal sealed class MemoryGraph : IRelationGraph
{
    private readonly List<(string ObjectType, string ObjectId, string Relation, string SubjectType, string SubjectId)> _tuples = new();

    public int Queries { get; private set; }

    public MemoryGraph Add(string objectType, string objectId, string relation, string subjectType, string subjectId)
    {
        _tuples.Add((objectType, objectId, relation, subjectType, subjectId));
        return this;
    }

    public Task<IReadOnlyList<string>> GetSubjectIdsAsync(string objectType, string objectId, string relation, string subjectType,
        CancellationToken cancellationToken = default)
    {
        Queries++;
        IReadOnlyList<string> subjects = _tuples
            .Where(t => t.ObjectType == objectType && t.ObjectId == objectId && t.Relation == relation && t.SubjectType == subjectType)
            .Select(t => t.SubjectId).Distinct().ToList();
        return Task.FromResult(subjects);
    }
}
