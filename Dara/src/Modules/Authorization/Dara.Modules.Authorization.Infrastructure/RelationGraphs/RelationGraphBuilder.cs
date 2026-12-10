using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Domain.RelationGraphs;

namespace Dara.Modules.Authorization.Infrastructure.RelationGraphs;

// filled by every module, built by the authorization module, which starts last
internal sealed class RelationGraphBuilder : IRelationGraphBuilder
{
    private readonly Dictionary<string, ResourceSchemaBuilder> _resources = [];
    private bool _isBuilt;

    public IResourceSchemaBuilder DefineResource(ResourceType resourceType)
    {
        // without this the resources of a module added too late would be missing with no error
        if (_isBuilt)
            throw new InvalidOperationException($"Resource {resourceType} is defined after the relation graph was built, the authorization module must be the last one");

        var resource = new ResourceSchemaBuilder(resourceType);
        if (!_resources.TryAdd(resourceType.Value, resource))
            throw new InvalidOperationException($"Resource {resourceType} is defined twice");

        return resource;
    }

    internal RelationGraph Build()
    {
        _isBuilt = true;

        var graph = new RelationGraph(_resources.Values.Select(r => r.Build()));
        RelationGraphValidator.EnsureValid(graph);
        return graph;
    }
}
