namespace Dara.Modules.Authorization.Domain.Schema;

// the schema with its access paths per role and the lookups a check needs; made by SchemaCompiler from the
// declarations, or restored from the stored schema and its stored paths (the api, which never compiles)
public sealed class CompiledSchema
{
    private readonly Dictionary<string, SchemaEntityType> _types;
    private readonly Dictionary<string, SchemaPermission> _permissions;
    private readonly Dictionary<string, SchemaRole> _roles;
    private readonly Dictionary<string, SchemaRelation> _relations;
    private readonly Dictionary<string, IReadOnlySet<string>> _implied;
    private readonly Dictionary<string, IReadOnlySet<string>> _above;
    private readonly Dictionary<string, IReadOnlySet<string>> _permissionsOfRole;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<AccessPath>> _paths;

    public SchemaModel Model { get; }

    public string Hash { get; }

    public SchemaEntityType CallerType { get; }

    internal CompiledSchema(SchemaModel model, IReadOnlyDictionary<string, IReadOnlyList<AccessPath>> paths)
    {
        Model = model;
        Hash = model.ComputeHash();
        _types = model.EntityTypes.ToDictionary(t => t.Code, StringComparer.Ordinal);
        _permissions = model.Permissions.ToDictionary(p => p.Code, StringComparer.Ordinal);
        _roles = model.Roles.ToDictionary(r => r.Code, StringComparer.Ordinal);
        _relations = model.Relations.ToDictionary(r => r.Key, StringComparer.Ordinal);
        CallerType = model.EntityTypes.Single(t => t.IsCaller);

        _implied = model.Roles.ToDictionary(r => r.Code, r => Implied(r.Code), StringComparer.Ordinal);
        _above = model.Roles.ToDictionary(r => r.Code,
            r => (IReadOnlySet<string>)model.Roles.Where(o => _implied[o.Code].Contains(r.Code)).Select(o => o.Code).ToHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal);
        _permissionsOfRole = model.Roles.ToDictionary(r => r.Code,
            r => (IReadOnlySet<string>)_implied[r.Code].SelectMany(c => _roles[c].PermissionCodes).ToHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal);
        _paths = paths;
    }

    // the api: the stored schema with the stored paths, as Dara.MigrationService compiled them
    public static CompiledSchema Restore(SchemaModel model, IReadOnlyDictionary<string, IReadOnlyList<AccessPath>> paths)
    {
        return new CompiledSchema(model, paths);
    }

    public IReadOnlyDictionary<string, IReadOnlyList<AccessPath>> Paths => _paths;

    public SchemaEntityType? FindType(string code) => _types.GetValueOrDefault(code);

    public SchemaPermission? FindPermission(string code) => _permissions.GetValueOrDefault(code);

    public SchemaRole? FindRole(string code) => _roles.GetValueOrDefault(code);

    public SchemaRelation? FindRelation(string objectType, string name) => _relations.GetValueOrDefault($"{objectType}#{name}");

    // the role and every subordinate, recursively: whoever holds the role holds them all
    public IReadOnlySet<string> ImpliedBy(string roleCode) => _implied[roleCode];

    // the roles of the same type whose holder holds this role (the role itself among them)
    public IReadOnlySet<string> RolesAbove(string roleCode) => _above[roleCode];

    // every permission of the role, those of its subordinates too
    public IReadOnlySet<string> PermissionsOf(string roleCode) => _permissionsOfRole[roleCode];

    // the roles of the type of the permission that allow it
    public IReadOnlySet<string> RolesWith(string permissionCode)
    {
        if (!_permissions.TryGetValue(permissionCode, out var permission))
            return new HashSet<string>();

        return Model.Roles.Where(r => r.EntityType == permission.EntityType && _permissionsOfRole[r.Code].Contains(permissionCode))
            .Select(r => r.Code).ToHashSet(StringComparer.Ordinal);
    }

    public IReadOnlyList<AccessPath> PathsOf(string roleCode) => _paths.GetValueOrDefault(roleCode) ?? [];

    // an entity of the type with the id of the caller is the caller: only the caller type (one graph, no projections)
    public bool IsCaller(string typeCode) => typeCode == CallerType.Code;

    private IReadOnlySet<string> Implied(string roleCode)
    {
        var implied = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>([roleCode]);
        while (pending.Count > 0)
        {
            var code = pending.Pop();
            if (!implied.Add(code) || !_roles.TryGetValue(code, out var role))
                continue;

            foreach (var subordinate in role.SubordinateCodes)
                pending.Push(subordinate);
        }

        return implied;
    }
}
