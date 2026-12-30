using System.Text.Json;
using Dara.BuildingBlocks.Application.Exceptions;

namespace Dara.BuildingBlocks.Infrastructure.Messaging.Queue;

// a message of the outbox, the inbox or the internal commands to json and back, with the json options of its module
public class MessageSerializer
{
    private readonly JsonSerializerOptions _options;

    public MessageSerializer(JsonSerializerOptions options)
    {
        _options = options;
    }

    public string Write(object message)
    {
        return JsonSerializer.Serialize(message, message.GetType(), _options);
    }

    // the same text always fails the same way, so a failure is permanent
    public T Read<T>(string typeName, string content, Func<string, Type> getType) where T : class
    {
        try
        {
            if (JsonSerializer.Deserialize(content, getType(typeName), _options) is T message)
                return message;
        }
        catch (Exception ex)
        {
            throw new PermanentFailureException($"A stored message of type {typeName} cannot be read", ex);
        }

        throw new PermanentFailureException($"A stored message of type {typeName} is not a {typeof(T).Name}");
    }
}
