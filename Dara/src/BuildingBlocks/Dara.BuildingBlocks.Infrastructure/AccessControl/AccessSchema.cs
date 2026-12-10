namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

public sealed record AccessSchema(IReadOnlyList<ResourceSchema> Resources)
{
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

    public sealed class Builder
    {
        readonly List<ResourceSchema> _resources = [];

        public Builder HasResource(Resource resource, Action<ResourceSchema.Builder>? configure = null)
        {
            var builder = new ResourceSchema.Builder(resource);
            configure?.Invoke(builder);
            _resources.Add(builder.Build());
            return this;
        }

        public AccessSchema Build() => new([.. _resources]);
    }
}
