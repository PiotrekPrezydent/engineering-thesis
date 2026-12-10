using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Authorization.Application.Access.Schema;

// the access schema in memory, one per module container; loaded from the database before the host serves anything and
// never changed later, a new schema needs a restart
public class AccessSchemaStore
{
    private AccessSchema? _schema;
    private Dictionary<(string Resource, string Relation), IReadOnlyList<string>> _subjectTypes = [];
    private Dictionary<Permission, (Resource Resource, PermissionExpression Expression)> _permissions = [];

    public AccessSchema Schema => _schema ?? throw new InvalidOperationException("The access schema is not loaded yet");

    public void Load(AccessSchema schema)
    {
        _subjectTypes = schema.Resources
            .SelectMany(r => r.Relations.Select(x => (Key: (r.Resource.Name, x.Relation.Name), SubjectTypes: SubjectTypes.AllowedBy(x))))
            .ToDictionary(x => x.Key, x => x.SubjectTypes);
        _permissions = schema.Resources
            .SelectMany(r => r.Permissions.Select(p => (p.Permission, r.Resource, p.Expression)))
            .ToDictionary(x => x.Permission, x => (x.Resource, x.Expression));
        _schema = schema;
    }

    public bool HasResource(string resource) => Schema.Resources.Any(r => r.Resource.Name == resource);

    // every permission is defined on exactly one resource
    public (Resource Resource, PermissionExpression Expression)? FindPermission(Permission permission)
    {
        _ = Schema;
        return _permissions.TryGetValue(permission, out var found) ? found : null;
    }

    public bool IsRelationDeclared(string resource, string relation, string subjectType)
    {
        _ = Schema;
        return _subjectTypes.TryGetValue((resource, relation), out var allowed) && allowed.Contains(subjectType);
    }

    // who has it gives the relation through the api; a relation without it comes only from the facts of its module
    public Permission? FindGrantPermission(string resource, string relation) => FindOn(resource, $"grant_{resource}_{relation}");

    public IReadOnlyList<Permission> GetGrantPermissions(string resource)
    {
        return Schema.Resources.Where(r => r.Resource.Name == resource)
            .SelectMany(r => r.Relations)
            .Select(r => FindGrantPermission(resource, r.Relation.Name))
            .OfType<Permission>()
            .ToList();
    }

    // a caller without it must not learn that the object exists
    public Permission? FindReadPermission(string resource) => FindOn(resource, $"get_{resource}");

    private Permission? FindOn(string resource, string permissionName)
    {
        var permission = new Permission(permissionName);
        return FindPermission(permission) is { } found && found.Resource.Name == resource ? permission : null;
    }
}
