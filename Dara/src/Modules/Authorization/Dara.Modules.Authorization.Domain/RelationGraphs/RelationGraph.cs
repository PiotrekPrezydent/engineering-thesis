using System.Collections.Frozen;

namespace Dara.Modules.Authorization.Domain.RelationGraphs;

// the resources of all modules with their relations and permissions; built at every start, only in memory. An unknown
// name gives false or null, the caller decides whether it is an error
public sealed class RelationGraph
{
    private readonly FrozenDictionary<string, CompiledResource> _resources;

    public IReadOnlyCollection<CompiledResource> Resources => _resources.Values;

    public RelationGraph(IEnumerable<CompiledResource> resources)
    {
        _resources = resources.ToFrozenDictionary(r => r.Type);
    }

    public CompiledResource? FindResource(string resourceType) => _resources.GetValueOrDefault(resourceType);

    public CompiledRule? FindPermission(string resourceType, string permission) =>
        FindResource(resourceType)?.Permissions.GetValueOrDefault(permission);

    public bool IsRelationAllowed(string objectType, string relation, string subjectType, string? subjectRelation)
    {
        // the relation of a subject set comes only in its own argument, never inside the type
        if (subjectType.Contains('#'))
            return false;

        var subject = subjectRelation is null ? subjectType : $"{subjectType}#{subjectRelation}";
        return FindResource(objectType)?.Relations.GetValueOrDefault(relation)?.Contains(subject) ?? false;
    }

    // who has it gives the relation through the api
    public string? FindGrantPermission(string resourceType, string relation) => FindName(resourceType, $"grant_{resourceType}_{relation}");

    public IReadOnlyList<string> GetGrantPermissions(string resourceType)
    {
        var relations = FindResource(resourceType)?.Relations.Keys ?? [];
        return relations.Select(r => FindGrantPermission(resourceType, r)).OfType<string>().ToList();
    }

    // a caller without it must not learn that the object exists
    public string? FindReadPermission(string resourceType) => FindName(resourceType, $"get_{resourceType}");

    private string? FindName(string resourceType, string permission) => FindPermission(resourceType, permission) is null ? null : permission;
}
