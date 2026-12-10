using Dara.BuildingBlocks.Application.AccessControl;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// finds mistakes the definitions do not see; works on the merged schema of all modules and on the schema of one module
public static class AccessSchemaValidator
{
    public static void EnsureValid(AccessSchema schema)
    {
        var errors = Validate(schema);
        if (errors.Count > 0)
            throw new InvalidOperationException($"Access schema is not valid:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");
    }

    public static IReadOnlyList<string> Validate(AccessSchema schema)
    {
        var errors = new List<string>();

        errors.AddRange(Repeated(schema.Resources.Select(r => r.Resource.Name))
            .Select(name => $"resource {name} is defined more than once"));

        foreach (var permission in schema.Resources
                     .SelectMany(r => r.Permissions.Select(p => (Permission: p.Permission.Name, Resource: r.Resource.Name)))
                     .Distinct()
                     .GroupBy(p => p.Permission)
                     .Where(g => g.Count() > 1))
            errors.Add($"permission {permission.Key} is defined on more than one resource: {string.Join(", ", permission.Select(p => p.Resource))}");

        // a repeated name is already reported, the first definition is enough for the other checks
        var resources = schema.Resources.DistinctBy(r => r.Resource).ToDictionary(r => r.Resource);

        foreach (var resource in schema.Resources)
        {
            var name = resource.Resource.Name;
            errors.AddRange(Repeated(resource.Relations.Select(r => r.Relation.Name))
                .Select(relation => $"relation {name}#{relation} is defined more than once"));
            errors.AddRange(Repeated(resource.Permissions.Select(p => p.Permission.Name))
                .Select(permission => $"permission {permission} is defined more than once on {name}"));

            foreach (var relation in resource.Relations)
                ValidateSubjects(resource, relation, resources, errors);

            foreach (var permission in resource.Permissions)
                ValidateExpression(resource, permission.Permission, permission.Expression, resources, errors);
        }

        FindCycles(resources, errors);
        return errors;
    }

    static IEnumerable<string> Repeated(IEnumerable<string> names) =>
        names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key);

    static void ValidateSubjects(ResourceSchema resource, RelationSchema relation,
        Dictionary<Resource, ResourceSchema> resources, List<string> errors)
    {
        var name = $"{resource.Resource.Name}#{relation.Relation.Name}";

        foreach (var subject in relation.AllowedSubjects.Where(s => !resources.ContainsKey(s)))
            errors.Add($"relation {name} allows an unknown resource {subject.Name}");

        foreach (var set in relation.AllowedSubjectSets)
        {
            if (!resources.TryGetValue(set.Resource, out var subject))
                errors.Add($"relation {name} allows a set of an unknown resource {set.Resource.Name}");
            else if (!HasRelation(subject, set.Relation))
                errors.Add($"relation {name} allows a set of an unknown relation {set.Resource.Name}#{set.Relation.Name}");
        }
    }

    static void ValidateExpression(ResourceSchema resource, Permission permission, PermissionExpression expression,
        Dictionary<Resource, ResourceSchema> resources, List<string> errors)
    {
        switch (expression)
        {
            case RelationTerm t when !HasRelation(resource, t.Relation):
                errors.Add($"permission {permission.Name} uses a relation {t.Relation.Name} {resource.Resource.Name} does not have");
                break;
            case PermissionTerm t when !HasPermission(resource, t.Permission):
                errors.Add($"permission {permission.Name} uses a permission {t.Permission.Name} {resource.Resource.Name} does not have");
                break;
            case ThroughRelationTerm t:
                ValidateThrough(resource, permission, t.Via, $"relation {t.Relation.Name}", parent => HasRelation(parent, t.Relation), resources, errors);
                break;
            case ThroughPermissionTerm t:
                ValidateThrough(resource, permission, t.Via, $"permission {t.Permission.Name}", parent => HasPermission(parent, t.Permission), resources, errors);
                break;
            case Union or Intersection or Exclusion:
                foreach (var operand in OperandsOf(expression))
                    ValidateExpression(resource, permission, operand, resources, errors);
                break;
        }
    }

    static void ValidateThrough(ResourceSchema resource, Permission permission, Relation via, string target,
        Func<ResourceSchema, bool> hasTarget, Dictionary<Resource, ResourceSchema> resources, List<string> errors)
    {
        if (!HasRelation(resource, via))
        {
            errors.Add($"permission {permission.Name} goes through a relation {via.Name} {resource.Resource.Name} does not have");
            return;
        }

        foreach (var parent in ParentsOf(resource, via, resources).Where(parent => !hasTarget(parent)))
            errors.Add($"permission {permission.Name} goes through {via.Name} to {parent.Resource.Name}, which has no {target}");
    }

    static void FindCycles(Dictionary<Resource, ResourceSchema> resources, List<string> errors)
    {
        var finished = new HashSet<(Resource, Permission)>();
        var path = new List<(Resource Resource, Permission Permission)>();

        foreach (var resource in resources.Values)
        foreach (var permission in resource.Permissions)
            Visit(resource, permission);

        void Visit(ResourceSchema resource, PermissionSchema permission)
        {
            var node = (resource.Resource, permission.Permission);
            if (finished.Contains(node))
                return;

            var start = path.IndexOf(node);
            if (start >= 0)
            {
                var cycle = path.Skip(start).Append(node).Select(n => n.Item2.Name);
                errors.Add($"permissions depend on each other: {string.Join(" -> ", cycle)}");
                return;
            }

            path.Add(node);
            foreach (var (nextResource, nextPermission) in DependenciesOf(resource, permission.Expression, resources))
                Visit(nextResource, nextPermission);
            path.RemoveAt(path.Count - 1);
            finished.Add(node);
        }
    }

    static IEnumerable<(ResourceSchema, PermissionSchema)> DependenciesOf(ResourceSchema resource, PermissionExpression expression,
        Dictionary<Resource, ResourceSchema> resources) => expression switch
    {
        PermissionTerm t => PermissionOf(resource, t.Permission),
        ThroughPermissionTerm t => ParentsOf(resource, t.Via, resources).SelectMany(parent => PermissionOf(parent, t.Permission)),
        _ => OperandsOf(expression).SelectMany(operand => DependenciesOf(resource, operand, resources))
    };

    static IEnumerable<(ResourceSchema, PermissionSchema)> PermissionOf(ResourceSchema resource, Permission permission) =>
        resource.Permissions.Where(p => p.Permission == permission).Take(1).Select(p => (resource, p));

    static IEnumerable<PermissionExpression> OperandsOf(PermissionExpression expression) => expression switch
    {
        Union u => u.Operands,
        Intersection i => i.Operands,
        Exclusion e => [e.Base, e.Excluded],
        _ => []
    };

    // resources the relation may point to; unknown ones are reported with the relation
    static IEnumerable<ResourceSchema> ParentsOf(ResourceSchema resource, Relation via, Dictionary<Resource, ResourceSchema> resources) =>
        resource.Relations.Where(r => r.Relation == via)
            .SelectMany(r => r.AllowedSubjects.Concat(r.AllowedSubjectSets.Select(s => s.Resource)))
            .Distinct()
            .Where(resources.ContainsKey)
            .Select(subject => resources[subject]);

    static bool HasRelation(ResourceSchema resource, Relation relation) =>
        resource.Relations.Any(r => r.Relation == relation);

    static bool HasPermission(ResourceSchema resource, Permission permission) =>
        resource.Permissions.Any(p => p.Permission == permission);
}
