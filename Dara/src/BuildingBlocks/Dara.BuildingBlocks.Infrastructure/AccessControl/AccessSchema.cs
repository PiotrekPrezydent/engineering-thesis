namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

public sealed record AccessSchema(IReadOnlyList<ResourceSchema> Resources)
{
    public static AccessSchema Of(params IEnumerable<ResourceDefinition> resources) => new([.. resources.Select(r => r.ToSchema())]);

    // a resource without relations and permissions is only a subject, so more modules may declare the same one;
    // any other repeated name stays in the result and the validator reports it
    public static AccessSchema Merge(IEnumerable<AccessSchema> schemas)
    {
        var resources = new List<ResourceSchema>();
        foreach (var group in schemas.SelectMany(s => s.Resources).GroupBy(r => r.Resource))
        {
            var defined = group.Where(r => !r.IsSubjectOnly).ToList();
            if (defined.Count > 0)
                resources.AddRange(defined);
            else
                resources.Add(group.First());
        }

        return new AccessSchema(resources);
    }
}
