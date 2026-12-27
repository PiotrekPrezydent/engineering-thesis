namespace Dara.BuildingBlocks.Application.AccessControl;

// every module adds its own resources; no Build here, only authorization builds the graph
public interface IRelationGraphBuilder
{
    IResourceSchemaBuilder DefineResource(ResourceType resourceType);
}
