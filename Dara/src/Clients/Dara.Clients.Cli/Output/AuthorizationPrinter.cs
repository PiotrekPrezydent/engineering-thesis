using Dara.Contracts.Authorization.Responses;
using Dara.Contracts.Authorization.Values;

namespace Dara.Clients.Cli.Output;

// the schema of access, relation tuples as type:id#relation@subject and the answer of a check; a relation the api can
// grant (its resource has the permission grant_{type}_{relation}) is marked
public sealed class AuthorizationPrinter(ConsoleOutput output)
{
    public void PrintSchema(IReadOnlyList<AccessResourceResponse> schema)
    {
        var lines = new List<string>();
        foreach (var resource in schema)
        {
            lines.Add(resource.Type);
            foreach (var relation in resource.Relations)
            {
                var mark = IsGrantable(resource, relation.Name) ? " (grantable)" : "";
                lines.Add($"  relation {relation.Name}{mark}: {string.Join(" | ", relation.AllowedSubjects)}");
            }

            foreach (var permission in resource.Permissions)
                lines.Add($"  permission {permission.Name} = {permission.Expression}");
        }

        if (lines.Count == 0)
            lines.Add("the schema is empty");

        output.Lines(lines);
    }

    public void PrintRelations(IReadOnlyList<RelationTupleResponse> relations, IReadOnlyList<AccessResourceResponse> schema)
    {
        if (relations.Count == 0)
        {
            output.Line("no relations");
            return;
        }

        output.Lines(relations.Select(r =>
        {
            var subject = r.SubjectRelation is null ? $"{r.SubjectType}:{r.SubjectId}" : $"{r.SubjectType}:{r.SubjectId}#{r.SubjectRelation}";
            var resource = schema.FirstOrDefault(s => s.Type == r.ResourceType);
            var mark = resource != null && IsGrantable(resource, r.Relation) ? "  (grantable)" : "";
            return $"{r.ResourceType}:{r.ResourceId}#{r.Relation}@{subject}{mark}";
        }));
    }

    public void PrintCheck(string resourceType, string permission, Guid resourceId, bool allowed)
    {
        output.Line($"{permission} on {resourceType}:{resourceId}: {(allowed ? "allowed" : "not allowed")}");
    }

    private static bool IsGrantable(AccessResourceResponse resource, string relation)
    {
        var grant = GrantPermissions.Of(resource.Type, relation);
        return resource.Permissions.Any(p => p.Name == grant);
    }
}
