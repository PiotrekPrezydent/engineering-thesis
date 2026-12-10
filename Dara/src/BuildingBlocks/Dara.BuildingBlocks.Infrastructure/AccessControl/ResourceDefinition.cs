using Dara.BuildingBlocks.Application.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// how a module writes one resource down; without relations and permissions the resource is only a subject
public sealed class ResourceDefinition(Resource resource)
{
    public DefinitionDictionary<Relation, RelationSubjects> Relations { get; } = [];
    public DefinitionDictionary<Permission, PermissionExpression> Permissions { get; } = [];

    public ResourceSchema ToSchema() => new(
        resource,
        [.. Relations.Select(r => new RelationSchema(r.Key, r.Value.Resources, r.Value.Sets))],
        [.. Permissions.Select(p => new PermissionSchema(p.Key, p.Value))]);
}

// a name written twice throws instead of replacing the first value
public sealed class DefinitionDictionary<TKey, TValue> : Dictionary<TKey, TValue> where TKey : notnull
{
    public new TValue this[TKey key]
    {
        set => Add(key, value);
    }
}
