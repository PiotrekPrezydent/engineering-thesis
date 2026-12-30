namespace Dara.BuildingBlocks.Application.AccessControl;

// the language in which every module describes the access to its own resources; it is shared, so a module does not depend on
// authorization, which implements it. No Build here, only authorization builds the graph
public interface IRelationGraphBuilder
{
    IResourceSchemaBuilder DefineResource(ResourceType resourceType);
}
