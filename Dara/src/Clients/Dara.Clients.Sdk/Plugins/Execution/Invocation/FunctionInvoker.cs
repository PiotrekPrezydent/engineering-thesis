using System.Reflection;
using System.Text.Json;

namespace Dara.Clients.Sdk.Plugins.Execution.Invocation;

// runs a function on a new instance of its class (its empty constructor) for every call, in the process of the app and
// in the process of a plugin alike: Task and ValueTask are awaited, void gives no result, the result goes to json the
// way the server checks it; an exception of the function or of its constructor is the error of the call
internal static class FunctionInvoker
{
    // the arguments of the model with the values of the settings of the installation; a value that does not bind fails
    // the call before the class is created
    public static Task<FunctionOutcome> InvokeAsync(Type type, MethodInfo method, string argumentsJson,
        IReadOnlyDictionary<string, string> defaultValues, IReadOnlyDictionary<string, string> fixedValues, CancellationToken cancellationToken)
    {
        object?[] arguments;
        try
        {
            arguments = ArgumentBinder.Bind(method, ArgumentBinder.ReadArguments(argumentsJson), defaultValues, fixedValues, cancellationToken);
        }
        catch (ArgumentBindingException e)
        {
            return Task.FromResult(new FunctionOutcome(false, null, e.Message));
        }

        return InvokeAsync(type, method, arguments);
    }

    public static async Task<FunctionOutcome> InvokeAsync(Type type, MethodInfo method, object?[] arguments)
    {
        object? instance = null;
        try
        {
            instance = Activator.CreateInstance(type);
            var returned = method.Invoke(instance, arguments);
            var (value, valueType) = await UnwrapAsync(method.ReturnType, returned);
            return new FunctionOutcome(true, valueType is null || value is null ? null : JsonSerializer.Serialize(value, valueType, PluginJson.Options), null);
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
