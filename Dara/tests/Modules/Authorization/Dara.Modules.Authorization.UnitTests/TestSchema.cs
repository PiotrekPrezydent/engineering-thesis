using Dara.Modules.Authorization.Domain.Access;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.UnitTests;

// a small server like Dara, one graph: clients of accounts (Identity), groups whose members are clients (Groups),
// folders in folders owned by clients (Docs) with public folders and viewers granted through the api
internal static class TestSchema
{
    public static SchemaModel Model(Func<List<SchemaRelation>, List<SchemaRelation>>? relations = null) => SchemaModel.Create(
        [
            new SchemaEntityType("Identity.Client", "Identity", IsCaller: true),
            new SchemaEntityType("Identity.User", "Identity"),
            new SchemaEntityType("Groups.Group", "Groups"),
            new SchemaEntityType("Docs.Folder", "Docs")
        ],
        [
            new SchemaPermission("identity.client.manage_access", "Identity.Client"),
            new SchemaPermission("identity.user.read", "Identity.User"),
            new SchemaPermission("groups.group.read", "Groups.Group"),
            new SchemaPermission("groups.group.send_message", "Groups.Group"),
            new SchemaPermission("groups.group.manage_access", "Groups.Group"),
            new SchemaPermission("docs.folder.read", "Docs.Folder"),
            new SchemaPermission("docs.folder.edit", "Docs.Folder")
        ],
        [
            Role("Identity.ClientActor", "Identity.Client", [], heldBySelf: true),
            Role("Identity.ClientOwner", "Identity.Client", ["identity.client.manage_access"], ["Identity.ClientActor"]),
            Role("Identity.AccountOwner", "Identity.User", ["identity.user.read"]),
            Role("Groups.Reader", "Groups.Group", ["groups.group.read"]),
            Role("Groups.Member", "Groups.Group", ["groups.group.send_message"], ["Groups.Reader"]),
            Role("Groups.Owner", "Groups.Group", ["groups.group.manage_access"], ["Groups.Member"],
                manageable: ["Groups.Owner", "Groups.Member", "Groups.Reader"]),
            Role("Docs.FolderReader", "Docs.Folder", ["docs.folder.read"]),
            Role("Docs.FolderOwner", "Docs.Folder", ["docs.folder.edit"], ["Docs.FolderReader"], manageable: ["Docs.FolderReader"])
        ],
        (relations ?? (r => r))(
        [
            new SchemaRelation("mainPanel", "Identity.User", "Identity.Client", ["Identity.AccountOwner"], []),
            new SchemaRelation("account", "Identity.Client", "Identity.User", [], [new SchemaRolePass("Identity.AccountOwner", "Identity.ClientOwner")]),
            new SchemaRelation("owner", "Groups.Group", "Identity.Client", [], [new SchemaRolePass("Identity.ClientActor", "Groups.Owner")]),
            new SchemaRelation("member", "Groups.Group", "Identity.Client", [], [new SchemaRolePass("Identity.ClientActor", "Groups.Member")]),
            new SchemaRelation("owner", "Docs.Folder", "Identity.Client", [], [new SchemaRolePass("Identity.ClientActor", "Docs.FolderOwner")]),
            new SchemaRelation("viewer", "Docs.Folder", "Identity.Client", ["Docs.FolderReader"], [], Manageable: true),
            new SchemaRelation("parent", "Docs.Folder", "Docs.Folder", [],
                [new SchemaRolePass("Docs.FolderOwner", "Docs.FolderOwner"), new SchemaRolePass("Docs.FolderReader", "Docs.FolderReader")])
        ]));

    public static SchemaRole Role(string code, string type, string[] permissions, string[]? subordinates = null, bool heldBySelf = false,
        string[]? manageable = null) =>
        new(code, type, code.Split('.')[0], permissions, subordinates ?? [], manageable ?? [], heldBySelf);

    public static CompiledSchema Compiled() => SchemaCompiler.Compile(Model());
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

    public Task<IReadOnlyCollection<string>> GetSubjectIdsAsync(string objectType, IReadOnlyCollection<string> objectIds, string relation,
        CancellationToken cancellationToken = default)
    {
        Queries++;
        IReadOnlyCollection<string> subjects = _tuples
            .Where(t => t.ObjectType == objectType && t.Relation == relation && objectIds.Contains(t.ObjectId))
            .Select(t => t.SubjectId).Distinct().ToList();
        return Task.FromResult(subjects);
    }

    public Task<bool> HasSubjectAsync(string objectType, IReadOnlyCollection<string> objectIds, string relation, IReadOnlyCollection<string> subjectIds,
        CancellationToken cancellationToken = default)
    {
        Queries++;
        return Task.FromResult(_tuples.Any(t => t.ObjectType == objectType && t.Relation == relation && objectIds.Contains(t.ObjectId)
            && subjectIds.Contains(t.SubjectId)));
    }
}
