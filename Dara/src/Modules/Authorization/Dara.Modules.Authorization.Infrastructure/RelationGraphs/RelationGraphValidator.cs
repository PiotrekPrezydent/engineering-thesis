using Dara.Modules.Authorization.Domain.RelationGraphs;

namespace Dara.Modules.Authorization.Infrastructure.RelationGraphs;

// finds the mistakes a single definition does not see and reports all of them at once; a host with a wrong graph does
// not start
internal static class RelationGraphValidator
{
    public static void EnsureValid(RelationGraph graph)
    {
        var errors = new List<string>();
        foreach (var resource in graph.Resources)
        {
            foreach (var relation in resource.Relations.Keys)
                ValidateSubjects(graph, resource, relation, errors);

            foreach (var (permission, rule) in resource.Permissions)
                ValidateRule(graph, resource, $"permission {resource.Type}.{permission}", rule, errors);

            FindGrantsOfNothing(graph, resource, errors);
            FindCycles(resource, errors);
        }

        if (errors.Count > 0)
            throw new InvalidOperationException($"Relation graph is not valid:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");
    }

    private static void ValidateSubjects(RelationGraph graph, CompiledResource resource, string relation, List<string> errors)
    {
        var name = $"relation {resource.Type}#{relation}";
        if (resource.Relations[relation].Count == 0)
            errors.Add($"{name} allows no subject");

        foreach (var subject in resource.Relations[relation])
        {
            var parts = subject.Split('#', 2);
            if (graph.FindResource(parts[0]) is not { } subjectResource)
                errors.Add($"{name} allows an unknown resource {parts[0]}");
            else if (parts.Length == 2 && !subjectResource.Relations.ContainsKey(parts[1]))
                errors.Add($"{name} allows an unknown relation {subject}");
        }
    }

    private static void ValidateRule(RelationGraph graph, CompiledResource resource, string name, CompiledRule rule, List<string> errors)
    {
        switch (rule)
        {
            case CompiledRule.DirectRelation r when !resource.Relations.ContainsKey(r.Relation):
                errors.Add($"{name} uses relation {r.Relation}, which {resource.Type} does not have");
                break;

            case CompiledRule.ComputedUserset r when !resource.Permissions.ContainsKey(r.Permission):
                errors.Add($"{name} uses permission {r.Permission}, which {resource.Type} does not have");
                break;

            case CompiledRule.TupleToUserset r:
                ValidateTraverse(graph, resource, name, r, errors);
                break;

            case CompiledRule.Union { Children.Count: 0 } or CompiledRule.Intersection { Children.Count: 0 }:
                errors.Add($"{name} has an empty AnyOf or AllOf");
                break;

            default:
                foreach (var child in ChildrenOf(rule))
                    ValidateRule(graph, resource, name, child, errors);
                break;
        }
    }

    private static void ValidateTraverse(RelationGraph graph, CompiledResource resource, string name, CompiledRule.TupleToUserset rule, List<string> errors)
    {
        if (!resource.Relations.TryGetValue(rule.TupleRelation, out var parents))
        {
            errors.Add($"{name} goes through relation {rule.TupleRelation}, which {resource.Type} does not have");
            return;
        }

        // an unknown parent is reported with the relation
        foreach (var parent in parents.Select(p => p.Split('#')[0]).Distinct().Select(graph.FindResource).OfType<CompiledResource>())
        {
            var hasTarget = rule.IsPermission ? parent.Permissions.ContainsKey(rule.TargetName) : parent.Relations.ContainsKey(rule.TargetName);
            if (!hasTarget)
                errors.Add($"{name} goes through {rule.TupleRelation} to {parent.Type}, which has no {(rule.IsPermission ? "permission" : "relation")} {rule.TargetName}");
        }
    }

    // the api finds the permission of a relation by its name, so a misspelled one would leave the relation without anybody who
    // may give it, and nobody would notice
    private static void FindGrantsOfNothing(RelationGraph graph, CompiledResource resource, List<string> errors)
    {
        var known = graph.GetGrantPermissions(resource.Type);
        foreach (var permission in resource.Permissions.Keys.Where(p => p.StartsWith("grant_", StringComparison.Ordinal) && !known.Contains(p)))
            errors.Add($"permission {resource.Type}.{permission} is not the name of a grant, grant_{resource.Type}_<relation>");
    }

    // only permissions of the same object: a permission that comes back through a parent (a folder in a folder) is
    // right, there the walk ends with the tuples
    private static void FindCycles(CompiledResource resource, List<string> errors)
    {
        var finished = new HashSet<string>();
        var path = new List<string>();

        foreach (var permission in resource.Permissions.Keys)
            Visit(permission);

        void Visit(string permission)
        {
            if (finished.Contains(permission) || !resource.Permissions.TryGetValue(permission, out var rule))
                return;

            var start = path.IndexOf(permission);
            if (start >= 0)
            {
                errors.Add($"permissions of {resource.Type} depend on each other: {string.Join(" -> ", path.Skip(start).Append(permission))}");
                return;
            }

            path.Add(permission);
            foreach (var next in PermissionsIn(rule))
                Visit(next);
            path.RemoveAt(path.Count - 1);
            finished.Add(permission);
        }
    }

    private static IEnumerable<string> PermissionsIn(CompiledRule rule) =>
        rule is CompiledRule.ComputedUserset r ? [r.Permission] : ChildrenOf(rule).SelectMany(PermissionsIn);

    private static IEnumerable<CompiledRule> ChildrenOf(CompiledRule rule) => rule switch
    {
        CompiledRule.Union r => r.Children,
        CompiledRule.Intersection r => r.Children,
        CompiledRule.Exclusion r => [r.Base, r.Subtract],
        _ => []
    };
}
