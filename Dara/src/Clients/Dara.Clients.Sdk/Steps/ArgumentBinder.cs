using System.Reflection;
using System.Text.Json;

namespace Dara.Clients.Sdk.Steps;

// the value of every parameter of a method: a fixed value of the manifest always wins (an argument of the model is
// ignored), then the argument of the call, then a default value of the manifest, then the default of C#; a parameter of
// type CancellationToken gets the token of the client. A missing required value fails the call
internal static class ArgumentBinder
{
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
            return Convert(parameter, JsonDocument.Parse(fixedJson).RootElement, "the fixed value of the installation");
        if (arguments.TryGetValue(name, out var argument))
            return Convert(parameter, argument, "the argument of the call");
        if (defaultValues.TryGetValue(name, out var defaultJson))
            return Convert(parameter, JsonDocument.Parse(defaultJson).RootElement, "the default value of the installation");
        if (parameter.HasDefaultValue)
            return DefaultOf(parameter);

        throw new ArgumentBindingException($"the value of {name} is missing");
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
