using System.Security.Cryptography;
using System.Text;

namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// the same hash for schemas that mean the same: the order of declarations does not matter
public static class AccessSchemaFingerprint
{
    public static string Compute(AccessSchema schema)
    {
        var text = new StringBuilder();
        foreach (var resource in schema.Resources.OrderBy(r => r.Resource.Name, StringComparer.Ordinal))
        {
            text.Append("resource ").Append(resource.Resource.Name).Append('\n');

            foreach (var relation in resource.Relations.OrderBy(r => r.Relation.Name, StringComparer.Ordinal))
            {
                var subjects = relation.AllowedSubjects.Select(s => s.Name)
                    .Concat(relation.AllowedSubjectSets.Select(s => $"{s.Resource.Name}#{s.Relation.Name}"));
                text.Append("relation ").Append(relation.Relation.Name).Append(": ").Append(Join(subjects, " | ")).Append('\n');
            }

            foreach (var permission in resource.Permissions.OrderBy(p => p.Permission.Name, StringComparer.Ordinal))
                text.Append("permission ").Append(permission.Permission.Name).Append(" = ").Append(Describe(permission.Expression)).Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    static string Describe(PermissionExpression expression) => expression switch
    {
        RelationTerm t => $"relation:{t.Relation.Name}",
        PermissionTerm t => $"permission:{t.Permission.Name}",
        ThroughRelationTerm t => $"{t.Via.Name}->relation:{t.Relation.Name}",
        ThroughPermissionTerm t => $"{t.Via.Name}->permission:{t.Permission.Name}",
        SelfTerm => "self",
        Union u => $"({Join(u.Operands.Select(Describe), " + ")})",
        Intersection i => $"({Join(i.Operands.Select(Describe), " & ")})",
        Exclusion e => $"({Describe(e.Base)} - {Describe(e.Excluded)})",
        _ => throw new InvalidOperationException($"Unknown permission expression {expression.GetType().Name}")
    };

    static string Join(IEnumerable<string> parts, string separator) =>
        string.Join(separator, parts.Distinct().Order(StringComparer.Ordinal));
}
