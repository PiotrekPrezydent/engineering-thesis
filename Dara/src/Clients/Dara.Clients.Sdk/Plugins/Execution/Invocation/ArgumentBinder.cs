using System.Reflection;
using System.Text.Json;

namespace Dara.Clients.Sdk.Plugins.Execution.Invocation;

// the value of every parameter of a method by one rule of the settings of the installation (the manifest): a fixed value
// always wins (an argument of the model is ignored), then the argument of the call, then a default value of the setting,
// then the default of C#; a parameter of type CancellationToken gets the token of the call. A missing required value
// fails the call
internal static class ArgumentBinder
{
    // the arguments of the model are one json object, a parameter per property
    public static IReadOnlyDictionary<string, JsonElement> ReadArguments(string argumentsJson)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new ArgumentBindingException("the arguments are not a json object");

            return document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal);
        }
        catch (JsonException e)
        {
            throw new ArgumentBindingException($"the arguments are not json: {e.Message}");
        }
    }

    public static object?[] Bind(MethodInfo method, IReadOnlyDictionary<string, JsonElement> arguments, IReadOnlyDictionary<string, string> defaultValues,
        IReadOnlyDictionary<string, string> fixedValues, CancellationToken cancellationToken)
    {
        var parameters = method.GetParameters();
        var values = new object?[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
            values[i] = BindParameter(parameters[i], arguments, defaultValues, fixedValues, cancellationToken);

        return values;
    }

    private static object? BindParameter(ParameterInfo parameter, IReadOnlyDictionary<string, JsonElement> arguments,
        IReadOnlyDictionary<string, string> defaultValues, IReadOnlyDictionary<string, string> fixedValues, CancellationToken cancellationToken)
    {
        if (parameter.ParameterType == typeof(CancellationToken))
            return cancellationToken;

        var name = parameter.Name!;
        if (fixedValues.TryGetValue(name, out var fixedJson))
            return ConvertJson(parameter, fixedJson, "the fixed value of the installation");
        if (arguments.TryGetValue(name, out var argument))
            return Convert(parameter, argument, "the argument of the call");
        if (defaultValues.TryGetValue(name, out var defaultJson))
            return ConvertJson(parameter, defaultJson, "the default value of the installation");
        if (parameter.HasDefaultValue)
            return DefaultOf(parameter);

        throw new ArgumentBindingException($"the value of {name} is missing");
    }

    private static object? ConvertJson(ParameterInfo parameter, string json, string source)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return Convert(parameter, document.RootElement, source);
        }
        catch (JsonException e)
        {
            throw new ArgumentBindingException($"{source} of {parameter.Name} is not json: {e.Message}");
        }
    }

    private static object? Convert(ParameterInfo parameter, JsonElement value, string source)
    {
        try
        {
            var converted = value.Deserialize(parameter.ParameterType, PluginJson.Options);
            if (converted is null && parameter.ParameterType.IsValueType && Nullable.GetUnderlyingType(parameter.ParameterType) is null)
                throw new ArgumentBindingException($"{parameter.Name} takes no null ({source})");

            return converted;
        }
        catch (JsonException e)
        {
            throw new ArgumentBindingException($"{parameter.Name} cannot take {value.GetRawText()} from {source}: {e.Message}");
        }
        catch (NotSupportedException e)
        {
            throw new ArgumentBindingException($"{parameter.Name} of type {parameter.ParameterType.Name} cannot be read from json: {e.Message}");
        }
    }

    // the default of an enum comes as its number
    private static object? DefaultOf(ParameterInfo parameter)
    {
        var value = parameter.DefaultValue;
        if (value is null || value is DBNull || value == Missing.Value)
            return parameter.ParameterType.IsValueType && Nullable.GetUnderlyingType(parameter.ParameterType) is null
                ? Activator.CreateInstance(parameter.ParameterType)
                : null;

        var type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        return type.IsEnum ? Enum.ToObject(type, value) : value;
    }
}

internal sealed class ArgumentBindingException(string message) : Exception(message);
