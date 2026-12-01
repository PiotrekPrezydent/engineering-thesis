using System.Reflection;
using System.Text.Json;

namespace Dara.Clients.Core.Steps;

public sealed record FunctionOutcome(bool Succeeded, JsonElement? Result, string? Error);

// runs a function on a new instance of its class (TASK-ENG-034 29A): Task and ValueTask are awaited, void gives no
// result, the result goes to json the way the server checks it; an exception of the function is the error of the step
internal static class FunctionInvoker
{
    public static async Task<FunctionOutcome> InvokeAsync(Type type, MethodInfo method, object?[] arguments)
    {
        object? instance = null;
        try
        {
            instance = Activator.CreateInstance(type);
            var returned = method.Invoke(instance, arguments);
            var (value, valueType) = await UnwrapAsync(method.ReturnType, returned);
            return new FunctionOutcome(true, valueType is null || value is null ? null : JsonSerializer.SerializeToElement(value, valueType, PluginJson.Options), null);
        }
        catch (Exception e)
        {
            var thrown = e is TargetInvocationException { InnerException: { } inner } ? inner : e;
            return new FunctionOutcome(false, null, $"{thrown.GetType().Name}: {thrown.Message}");
        }
        finally
        {
            switch (instance)
            {
                case IAsyncDisposable asyncDisposable:
                    await asyncDisposable.DisposeAsync();
                    break;
                case IDisposable disposable:
                    disposable.Dispose();
                    break;
            }
        }
    }

    // the value and its declared type; null type for a function without a result
    private static async Task<(object? Value, Type? Type)> UnwrapAsync(Type returnType, object? returned)
    {
        if (returnType == typeof(void))
            return (null, null);

        if (returnType == typeof(Task))
        {
            await (Task)returned!;
            return (null, null);
        }

        if (returnType == typeof(ValueTask))
        {
            await (ValueTask)returned!;
            return (null, null);
        }

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
        {
            var task = (Task)returned!;
            await task;
            return (returnType.GetProperty(nameof(Task<object>.Result))!.GetValue(task), returnType.GetGenericArguments()[0]);
        }

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(ValueTask<>))
        {
            var task = (Task)returnType.GetMethod(nameof(ValueTask<object>.AsTask))!.Invoke(returned, null)!;
            await task;
            return (task.GetType().GetProperty(nameof(Task<object>.Result))!.GetValue(task), returnType.GetGenericArguments()[0]);
        }

        return (returned, returnType);
    }
}
