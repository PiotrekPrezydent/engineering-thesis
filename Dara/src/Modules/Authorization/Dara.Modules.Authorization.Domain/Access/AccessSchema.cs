namespace Dara.Modules.Authorization.Domain.Access;

// the access schema of the whole server, built in memory at the start of the host from the policies of all modules,
// like a schema of SpiceDB: every resource type has relations (each with one subject type) and permissions, and a
// permission is the sum of its terms: self, a relation whose tuple names the caller, or an arrow relation->permission
// to a permission of the subject of the relation (of any module). Nothing of it is stored: a changed policy is the new
// schema after a restart, and tuples of a relation no module declares any more are simply never read
public sealed class AccessSchema
{
    private readonly Dictionary<string, SchemaResource> _resources;
    private readonly Dictionary<string, SchemaRelation> _relations;
    private readonly Dictionary<string, SchemaPermission> _permissions;

    private AccessSchema(IReadOnlyList<SchemaResource> resources, SchemaResource caller)
    {
        Resources = resources;
        CallerType = caller.Type;
        ActAsPermission = caller.ActAsPermission!;
        _resources = resources.ToDictionary(r => r.Type, StringComparer.Ordinal);
        _relations = resources.SelectMany(r => r.Relations).ToDictionary(r => r.Key, StringComparer.Ordinal);
        _permissions = resources.SelectMany(r => r.Permissions).ToDictionary(p => p.Code, StringComparer.Ordinal);
    }

    public IReadOnlyList<SchemaResource> Resources { get; }

    // the type whose entities call the server (identity.client)
    public string CallerType { get; }

    // a tuple that names a client matches a caller that holds this permission on that client (identity.client:act_as)
    public string ActAsPermission { get; }

    public SchemaResource? FindResource(string type) => _resources.GetValueOrDefault(type);

    public SchemaRelation? FindRelation(string objectType, string name) => _relations.GetValueOrDefault($"{objectType}#{name}");

    public SchemaPermission? FindPermission(string code) => _permissions.GetValueOrDefault(code);

    // the schemas of all modules together; what one module cannot check alone is checked here: the subject types and
    // the permissions of the arrows may be of other modules, exactly one type is the caller type
    public static AccessSchema Create(IEnumerable<SchemaResource> resources)
    {
        var all = resources.OrderBy(r => r.Type, StringComparer.Ordinal).ToList();
        var errors = new List<string>();

        foreach (var type in all.GroupBy(r => r.Type, StringComparer.Ordinal).Where(g => g.Count() > 1))
            errors.Add($"resource type {type.Key} is declared more than once (by {string.Join(" and ", type.Select(r => r.Module))})");

        var callers = all.Where(r => r.ActAsPermission is not null).ToList();
        if (callers.Count != 1)
            errors.Add($"exactly one resource type is the caller type, found {callers.Count}");

        var types = all.Select(r => r.Type).ToHashSet(StringComparer.Ordinal);
        var permissions = all.SelectMany(r => r.Permissions).Select(p => p.Code).ToHashSet(StringComparer.Ordinal);
        var callerType = callers.Count == 1 ? callers[0].Type : null;

        foreach (var resource in all)
        {
            var relations = resource.Relations.ToDictionary(r => r.Name, StringComparer.Ordinal);
            foreach (var relation in resource.Relations.Where(r => !types.Contains(r.SubjectType)))
                errors.Add($"relation {relation.Key} has subject type {relation.SubjectType} no module declares");

            if (resource.Relations.Any(r => r.Grantable) && !permissions.Contains(SchemaPermission.ManageAccessOf(resource.Type)))
                errors.Add($"{resource.Type} has relations granted through the api but no {SchemaPermission.ManageAccessOf(resource.Type)}");

            foreach (var permission in resource.Permissions)
            {
                foreach (var term in permission.Terms)
                {
                    if (term.IsSelf)
                    {
                        if (resource.Type != callerType)
                            errors.Add($"{permission.Code} has the term self, which only a permission of the caller type has");
                        continue;
                    }

                    if (!relations.TryGetValue(term.Relation!, out var relation))
                        errors.Add($"{permission.Code} names relation {term.Relation} {resource.Type} does not declare");
                    else if (!term.IsArrow && callerType is not null && relation.SubjectType != callerType)
                        errors.Add($"{permission.Code} takes relation {relation.Key} alone, but its subjects are {relation.SubjectType}, not callers; point at a permission of them with an arrow");
                    else if (term.IsArrow && !permissions.Contains(term.SubjectPermission!))
                        errors.Add($"{permission.Code} points at {term.SubjectPermission}, which no module declares");
                    else if (term.IsArrow && SchemaPermission.ResourceTypeOf(term.SubjectPermission!) != relation.SubjectType)
                        errors.Add($"{permission.Code} points at {term.SubjectPermission}, no permission of the subject type {relation.SubjectType} of {relation.Key}");
                }
            }
        }

        if (callers.Count == 1 && callers[0].Permissions.All(p => p.Code != callers[0].ActAsPermission))
            errors.Add($"the caller type {callers[0].Type} does not declare {callers[0].ActAsPermission}");

        if (errors.Count > 0)
            throw new InvalidOperationException($"the access schema of the modules is invalid: {string.Join("; ", errors)}");

        return new AccessSchema(all, callers[0]);
    }
}

// ActAsPermission: set only on the caller type
public sealed record SchemaResource(string Type, string Module, IReadOnlyList<SchemaRelation> Relations, IReadOnlyList<SchemaPermission> Permissions,
    string? ActAsPermission = null);

// Grantable: a caller with manage_access on the object adds and removes its tuples through the api
public sealed record SchemaRelation(string ObjectType, string Name, string SubjectType, bool Grantable)
{
    public string Key => $"{ObjectType}#{Name}";
}

public sealed record SchemaPermission(string Code, IReadOnlyList<SchemaTerm> Terms)
{
    public string ResourceType => ResourceTypeOf(Code);

    public string Expression => string.Join(" + ", Terms.Select(t => t.Text));

    public static string ResourceTypeOf(string permissionCode) =>
        permissionCode.IndexOf(':') is var colon and > 0 ? permissionCode[..colon] : "";

    public static string ManageAccessOf(string resourceType) => $"{resourceType}:manage_access";
}

// self (no relation), a relation alone, or an arrow relation->permission of its subject
public sealed record SchemaTerm(string? Relation, string? SubjectPermission)
{
    public bool IsSelf => Relation is null;

    public bool IsArrow => SubjectPermission is not null;

    public string Text => IsSelf ? "self" : IsArrow ? $"{Relation}->{SubjectPermission}" : Relation!;
}
