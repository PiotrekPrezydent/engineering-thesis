using System.Text.Json;
using Dara.BuildingBlocks.Application.Exceptions;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// stored type name and json back to an object; the same text always fails the same way, so a failure is permanent
public static class MessageContentReader
{
    public static T Read<T>(string typeName, string content, Func<string, Type> getType) where T : class
    {
        try
        {
            if (JsonSerializer.Deserialize(content, getType(typeName)) is T message)
                return message;
        }
        catch (Exception ex)
        {
            throw new PermanentFailureException($"A stored message of type {typeName} cannot be read", ex);
        }

        throw new PermanentFailureException($"A stored message of type {typeName} is not a {typeof(T).Name}");
    }
}
