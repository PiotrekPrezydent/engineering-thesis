using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Schema;

// the one stored schema of the server (ADR-0035): the json of the declarations of all modules, its hash and the
// compiled access paths, one row per path; written only by Dara.MigrationService (and the in-memory test hosts) with
// AuthorizationSchemaWriter, read by the api at its start, which refuses to start when the hash differs from the
// schema of its code
public class AuthorizationSchema : Entity, IAggregateRoot
{
    // the only row
    public const int SingleId = 1;

    private List<SchemaPath> _paths = new();

    public int Id { get; private set; }
    public int FormatVersion { get; private set; }
    public string Hash { get; private set; }
    public string Content { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public IReadOnlyList<SchemaPath> Paths => _paths.AsReadOnly();

    private AuthorizationSchema() { }

    public static AuthorizationSchema Create(CompiledSchema compiled, DateTime now)
    {
        var schema = new AuthorizationSchema { Id = SingleId };
        schema.Store(compiled, now);
        return schema;
    }

    // what disappears with the new schema: the relations (object type and name) and the roles that are no longer
    // declared in the same shape, whose tuples and additional roles the writer removes; null when nothing changed
    public SchemaChange? Replace(CompiledSchema compiled, DateTime now)
    {
        if (Hash == compiled.Hash && FormatVersion == SchemaModel.FormatVersion)
            return null;

        var before = SchemaModel.FromJson(Content);
        var relations = compiled.Model.Relations.ToDictionary(r => r.Key, StringComparer.Ordinal);
        var removedRelations = before.Relations
            .Where(r => !relations.TryGetValue(r.Key, out var current) || current.SubjectType != r.SubjectType)
            .Select(r => r.Key)
            .ToList();
        var removedRoles = before.Roles
            .Where(r => compiled.FindRole(r.Code) is not { } current || current.EntityType != r.EntityType)
            .Select(r => r.Code)
            .ToList();

        Store(compiled, now);
        return new SchemaChange(removedRelations, removedRoles);
    }

    public CompiledSchema Restore()
    {
        var paths = _paths
            .GroupBy(p => p.RoleCode, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<AccessPath>)g.OrderBy(p => p.Number).Select(p => AccessPath.FromJson(p.Steps)).ToList(),
                StringComparer.Ordinal);
        return CompiledSchema.Restore(SchemaModel.FromJson(Content), paths);
    }

    private void Store(CompiledSchema compiled, DateTime now)
    {
        FormatVersion = SchemaModel.FormatVersion;
        Hash = compiled.Hash;
        Content = compiled.Model.ToJson();
        UpdatedAt = now;
        _paths = compiled.Paths
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .SelectMany(p => p.Value.Select((path, number) => SchemaPath.Of(p.Key, compiled.FindRole(p.Key)!.EntityType, number, path)))
            .ToList();
    }
}

// RemovedRelations: "<object type>#<name>"
public sealed record SchemaChange(IReadOnlyList<string> RemovedRelations, IReadOnlyList<string> RemovedRoles) : IValueObject;
