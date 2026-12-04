namespace Dara.Modules.Authorization.Domain.Schema;

// checks the schema of all modules together (what one module cannot check alone) and compiles the access paths of
// every role, once, in Dara.MigrationService (ADR-0035):
// a caller holds role Z on an entity of type T when it holds Z or a role above it (RolesAbove) by one of the ways:
// Self: the role is held by itself and the entity is the caller; Grant: a relation of T grants the role to its
// subject, the caller; Pass: a relation of T passes a role Y of its subject type to the role, so the paths of Y on the
// subject (of any type of the graph) follow a relation step; a relation of T to itself (a tree) gives
// a closure step (the subjects again and again) followed by the other ways of the same role; any other cycle is an
// error, as are paths longer than AccessPath.MaxSteps and more than MaxPathsPerRole paths of one role
public static class SchemaCompiler
{
    public const int MaxPathsPerRole = 64;

    public static CompiledSchema Compile(SchemaModel model)
    {
        var errors = Validate(model);
        if (errors.Count > 0)
            throw new InvalidOperationException($"the authorization schema of the modules is invalid: {string.Join("; ", errors)}");

        var schema = new CompiledSchema(model, new Dictionary<string, IReadOnlyList<AccessPath>>());
        var compiler = new PathCompiler(schema, errors);
        var paths = new Dictionary<string, IReadOnlyList<AccessPath>>(StringComparer.Ordinal);
        foreach (var role in model.Roles)
            paths[role.Code] = compiler.PathsOf(role.Code);

        if (errors.Count > 0)
            throw new InvalidOperationException($"the authorization schema of the modules cannot be compiled: {string.Join("; ", errors.Distinct())}");

        return CompiledSchema.Restore(model, paths);
    }

    private static List<string> Validate(SchemaModel model)
    {
        var errors = new List<string>();
        AddDuplicates(errors, "entity type", model.EntityTypes.Select(t => (t.Code, t.Module)));
        AddDuplicates(errors, "permission", model.Permissions.Select(p => (p.Code, ModuleOf(model, p.EntityType))));
        AddDuplicates(errors, "role", model.Roles.Select(r => (r.Code, r.Module)));

        var callers = model.EntityTypes.Where(t => t.IsCaller).Select(t => t.Code).ToList();
        if (callers.Count != 1)
            errors.Add($"exactly one entity type is the caller, found {callers.Count}{(callers.Count > 1 ? ": " + string.Join(", ", callers) : "")}");

        var types = model.EntityTypes.Select(t => t.Code).ToHashSet(StringComparer.Ordinal);
        var roles = model.Roles.GroupBy(r => r.Code, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        // what one module cannot check alone: the types and roles of other modules its relations name
        foreach (var relation in model.Relations)
        {
            if (!types.Contains(relation.ObjectType))
                errors.Add($"relation {relation.Key} is on type {relation.ObjectType} no module declares");

            if (!types.Contains(relation.SubjectType))
            {
                errors.Add($"relation {relation.Key} has subject type {relation.SubjectType} no module declares");
                continue;
            }

            foreach (var pass in relation.Passes.Where(p => !roles.TryGetValue(p.SubjectRole, out var role) || role.EntityType != relation.SubjectType))
                errors.Add($"relation {relation.Key} passes {pass.SubjectRole}, no declared role of its subject type {relation.SubjectType}");

            foreach (var code in relation.ObjectRoleCodes.Where(c => !roles.TryGetValue(c, out var role) || role.EntityType != relation.ObjectType))
                errors.Add($"relation {relation.Key} gives {code}, no declared role of {relation.ObjectType}");

            if (callers.Count == 1 && relation.GrantCodes.Count > 0 && relation.SubjectType != callers[0])
                errors.Add($"relation {relation.Key} grants roles to {relation.SubjectType}, which is not the caller type {callers[0]}");
        }

        return errors;
    }

    private static string ModuleOf(SchemaModel model, string typeCode)
    {
        return model.EntityTypes.FirstOrDefault(t => t.Code == typeCode)?.Module ?? "?";
    }

    private static void AddDuplicates(List<string> errors, string kind, IEnumerable<(string Code, string Module)> codes)
    {
        foreach (var group in codes.GroupBy(c => c.Code, StringComparer.Ordinal).Where(g => g.Count() > 1))
            errors.Add($"{kind} {group.Key} is declared more than once (by {string.Join(" and ", group.Select(c => c.Module))})");
    }

    private sealed class PathCompiler
    {
        private readonly CompiledSchema _schema;
        private readonly List<string> _errors;
        private readonly Stack<string> _expanding = new();

        public PathCompiler(CompiledSchema schema, List<string> errors)
        {
            _schema = schema;
            _errors = errors;
        }

        public IReadOnlyList<AccessPath> PathsOf(string roleCode)
        {
            var role = _schema.FindRole(roleCode)!;
            var paths = Expand(role.EntityType, _schema.RolesAbove(roleCode), skippedClosure: null);
            if (paths.Count > MaxPathsPerRole)
                _errors.Add($"role {roleCode} has {paths.Count} access paths, more than {MaxPathsPerRole}");

            foreach (var path in paths.Where(p => p.Steps.Count > AccessPath.MaxSteps))
                _errors.Add($"an access path of role {roleCode} has more than {AccessPath.MaxSteps} steps: {path.Text}");

            return paths;
        }

        // the ways to hold any of the accepted roles on an entity of the type; skippedClosure: the relation of the type to
        // itself whose closure leads here (followed once, not again)
        private List<AccessPath> Expand(string type, IReadOnlySet<string> accepted, string? skippedClosure)
        {
            var key = $"{type}[{string.Join(",", accepted.Order(StringComparer.Ordinal))}]{skippedClosure}";
            if (_expanding.Contains(key))
            {
                _errors.Add($"the relations form a cycle through {type} that is no relation of a type to itself: {string.Join(" <- ", _expanding.Reverse().Append(key))}");
                return [];
            }

            if (_expanding.Count > AccessPath.MaxSteps)
            {
                _errors.Add($"an access path through {type} has more than {AccessPath.MaxSteps} steps: {string.Join(" <- ", _expanding.Reverse())}");
                return [];
            }

            _expanding.Push(key);
            var paths = new List<AccessPath>();
            foreach (var roleCode in accepted.Order(StringComparer.Ordinal))
                paths.AddRange(WaysTo(type, roleCode, skippedClosure));
            _expanding.Pop();

            return paths.DistinctBy(p => p.ToJson(), StringComparer.Ordinal).ToList();
        }

        // the ways to hold exactly this role
        private IEnumerable<AccessPath> WaysTo(string type, string roleCode, string? skippedClosure)
        {
            var role = _schema.FindRole(roleCode)!;
            if (role.HeldBySelf)
                yield return new AccessPath([], PathTerminal.Self);

            foreach (var relation in _schema.Model.Relations.Where(r => r.ObjectType == type))
            {
                if (relation.GrantCodes.Contains(roleCode))
                    yield return new AccessPath([], PathTerminal.Grant(relation.Name));

                foreach (var pass in relation.Passes.Where(p => p.ObjectRole == roleCode))
                {
                    if (relation.IsRecursive)
                    {
                        if (relation.Name == skippedClosure)
                            continue;

                        var accepted = _schema.RolesAbove(roleCode);
                        var step = new PathStep(PathStepKind.Closure, type, type, relation.Name, Sorted(accepted));
                        foreach (var path in Expand(type, accepted, relation.Name))
                            yield return path.Prepend(step);
                    }
                    else
                    {
                        var accepted = _schema.RolesAbove(pass.SubjectRole);
                        var step = new PathStep(PathStepKind.Relation, type, relation.SubjectType, relation.Name, Sorted(accepted));
                        foreach (var path in Expand(relation.SubjectType, accepted, null))
                            yield return path.Prepend(step);
                    }
                }
            }
        }

        private static IReadOnlyList<string> Sorted(IReadOnlySet<string> codes) => codes.Order(StringComparer.Ordinal).ToList();
    }
}
