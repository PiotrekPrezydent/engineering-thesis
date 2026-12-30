using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dara.DevTools.Plugins;

// runs a function the way the client does (Dara.Clients.Sdk FunctionInvoker): a new instance of its class, Task and
// ValueTask awaited, the result as json with enums as names; an exception of the function is its error
public static class FunctionCall
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public sealed record Outcome(bool Succeeded, string Text);

    public static async Task<Outcome> InvokeAsync(PluginFunction function, object?[] arguments)
    {
        object? instance = null;
        try
        {
            instance = Activator.CreateInstance(function.Type);
            var returned = function.Method.Invoke(instance, arguments);
            var (value, type) = await UnwrapAsync(function.Method.ReturnType, returned);
            return new Outcome(true, type is null ? "(no result)" : JsonSerializer.Serialize(value, type, Json));
        }
        catch (Exception e)
        {
            var thrown = e is TargetInvocationException { InnerException: { } inner } ? inner : e;
            return new Outcome(false, $"{thrown.GetType().Name}: {thrown.Message}");
        }
        finally
        {
            if (instance is IAsyncDisposable asyncDisposable)
                await asyncDisposable.DisposeAsync();
            else if (instance is IDisposable disposable)
                disposable.Dispose();
        }
    }

    // the value and its type; null type for a function without a result
    private static async Task<(object? Value, Type? Type)> UnwrapAsync(Type returnType, object? returned)
    {
        if (returnType == typeof(void))
            return (null, null);

        if (returnType == typeof(ValueTask))
            returned = ((ValueTask)returned!).AsTask();
        else if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(ValueTask<>))
            returned = returnType.GetMethod(nameof(ValueTask<object>.AsTask))!.Invoke(returned, null);
        else if (!typeof(Task).IsAssignableFrom(returnType))
            return (returned, returnType);

        var task = (Task)returned!;
        await task;
        var resultType = returnType.IsGenericType ? returnType.GetGenericArguments()[0] : null;
        return resultType is null ? (null, null) : (task.GetType().GetProperty(nameof(Task<object>.Result))!.GetValue(task), resultType);
    }
}
