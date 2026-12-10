namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// resources, relations and permissions of one module; every read builds the schema, so read it once at start
public interface IModuleAccessSchema
{
    AccessSchema Schema { get; }
}
