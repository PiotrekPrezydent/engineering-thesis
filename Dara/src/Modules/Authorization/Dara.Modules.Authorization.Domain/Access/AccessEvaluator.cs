using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.Domain.Access;

// the check of ADR-0035: may the caller do this on that entity; default deny.
// 1. an additional role of the caller on the entity (or on every entity of its type) that allows it;
// 2. every compiled access path of the roles that allow it, from the entity: one query per step, the reached
//    entities after every step checked for an additional role of the caller the step accepts, then the terminal
//    (the caller among the reached entities, or a tuple naming the caller or "*");
// the first way that allows ends the check; one evaluator serves one check, so the steps shared by several paths
// (the same prefix) are read once
public sealed class AccessEvaluator
{
    private readonly CompiledSchema _schema;
    private readonly IRelationGraph _graph;
    private readonly Dictionary<string, IReadOnlyCollection<string>> _reached = new(StringComparer.Ordinal);

    public AccessEvaluator(CompiledSchema schema, IRelationGraph graph)
    {
        _schema = schema;
        _graph = graph;
    }

    public async Task<AccessDecision> CheckPermissionAsync(CallerAccess caller, string permissionCode, string objectId,
        CancellationToken cancellationToken = default)
    {
        if (_schema.FindPermission(permissionCode) is not { } permission)
            return AccessDecision.Denied;

        var roles = _schema.RolesWith(permissionCode);
        var paths = roles.Order(StringComparer.Ordinal).SelectMany(_schema.PathsOf).DistinctBy(p => p.ToJson(), StringComparer.Ordinal).ToList();
        return await EvaluateAsync(caller, permission.EntityType, objectId, roles.Order(StringComparer.Ordinal).ToList(), paths, cancellationToken);
    }

    // whether the caller holds the role (or one above it) on the entity
    public async Task<AccessDecision> CheckRoleAsync(CallerAccess caller, string roleCode, string objectId, CancellationToken cancellationToken = default)
    {
        if (_schema.FindRole(roleCode) is not { } role)
            return AccessDecision.Denied;

        var accepted = _schema.RolesAbove(roleCode).Order(StringComparer.Ordinal).ToList();
        return await EvaluateAsync(caller, role.EntityType, objectId, accepted, _schema.PathsOf(roleCode), cancellationToken);
    }

    private async Task<AccessDecision> EvaluateAsync(CallerAccess caller, string type, string objectId, IReadOnlyList<string> accepted,
        IReadOnlyList<AccessPath> paths, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<string> start = [objectId];
        if (caller.FindAccepted(type, start, accepted) is { } held)
            return AccessDecision.AllowedVia($"role {held.RoleCode} on {held.ObjectType}:{held.ObjectId}");

        foreach (var path in paths)
        {
            var decision = await FollowAsync(caller, type, objectId, path, cancellationToken);
            if (decision.Allowed)
                return decision;
        }

        return AccessDecision.Denied;
    }

    private async Task<AccessDecision> FollowAsync(CallerAccess caller, string type, string objectId, AccessPath path, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<string> reached = [objectId];
        var prefix = $"{type}:{objectId}";
        foreach (var step in path.Steps)
        {
            prefix += " > " + step.Text;
            // a prefix shared with a path followed before is read once; the accepted roles may differ, so they are checked
            // on every path (in memory)
            if (!_reached.TryGetValue(prefix, out var known))
            {
                known = await StepAsync(step, reached, cancellationToken);
                _reached[prefix] = known;
            }

            reached = known;
            if (reached.Count == 0)
                return AccessDecision.Denied;

            if (caller.FindAccepted(step.ToType, reached, step.AcceptedRoles) is { } held)
                return AccessDecision.AllowedVia($"{prefix} with role {held.RoleCode} on {held.ObjectType}:{held.ObjectId}");
        }

        var found = path.Terminal.Kind switch
        {
            PathTerminalKind.Self => reached.Contains(caller.CallerId),
            _ => await _graph.HasSubjectAsync(path.Steps.Count == 0 ? type : path.Steps[^1].ToType, reached, path.Terminal.Relation!,
                [caller.CallerId, CallerAccess.AllEntities], cancellationToken)
        };

        return found ? AccessDecision.AllowedVia($"{prefix} > {path.Terminal.Text}") : AccessDecision.Denied;
    }

    private async Task<IReadOnlyCollection<string>> StepAsync(PathStep step, IReadOnlyCollection<string> reached, CancellationToken cancellationToken)
    {
        switch (step.Kind)
        {
            case PathStepKind.Relation:
                return (await _graph.GetSubjectIdsAsync(step.FromType, reached, step.Relation!, cancellationToken))
                    .Where(id => id != CallerAccess.AllEntities).ToHashSet(StringComparer.Ordinal);

            default:
                // a tree: the subjects, their subjects and so on, every entity once, up to MaxClosureHops levels
                var visited = new HashSet<string>(reached, StringComparer.Ordinal);
                var found = new HashSet<string>(StringComparer.Ordinal);
                IReadOnlyCollection<string> current = reached;
                for (var hop = 0; hop < PathStep.MaxClosureHops && current.Count > 0; hop++)
                {
                    var next = (await _graph.GetSubjectIdsAsync(step.FromType, current, step.Relation!, cancellationToken))
                        .Where(id => id != CallerAccess.AllEntities && visited.Add(id)).ToList();
                    found.UnionWith(next);
                    current = next;
                }

                return found;
        }
    }
}
