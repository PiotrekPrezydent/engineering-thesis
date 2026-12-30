namespace Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands.Mapping;

public interface IInternalCommandsTypeMapper
{
    // throws for a type that cannot be queued (not a command of the module, or a command with a result)
    string GetTypeNameForCommandWithType(Type type);

    Type GetTypeForCommandWithTypeName(string typeName);
}
