namespace Dara.BuildingBlocks.Infrastructure.AccessControl;

// resources, relations and permissions of one module
public interface IModuleAccessSchema
{
    AccessSchema Schema { get; }
}
