using System.Reflection;
using System.Text.Json;
using Dara.Shared.Contracts.Plugins;

namespace Dara.Clients.Core.Steps;

// the value of every parameter of a function (ADR-0030 point 8): a Fixed binding always takes its variable (a value of
// the step is ignored), then the value of the step, then a Preset variable, then the default of C#; a parameter of type
// CancellationToken gets the token of the client. A missing required value fails the step
internal static class ArgumentBinder
{
    public const string Fixed = "Fixed";
    public const string Preset = "Preset";

    public static object?[] Bind(MethodInfo method, IReadOnlyDictionary<string, JsonElement> arguments, IReadOnlyList<ClientBindingDto> bindings,
        IReadOnlyDictionary<string, string> variables, CancellationToken cancellationToken)
    {
        var parameters = method.GetParameters();
        var values = new object?[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
            values[i] = BindParameter(parameters[i], arguments, bindings, variables, cancellationToken);

        return values;
    }

    private static object? BindParameter(ParameterInfo parameter, IReadOnlyDictionary<string, JsonElement> arguments,
        IReadOnlyList<ClientBindingDto> bindings, IReadOnlyDictionary<string, string> variables, CancellationToken cancellationToken)
    {
        if (parameter.ParameterType == typeof(CancellationToken))
            return cancellationToken;

        var name = parameter.Name!;
        var binding = bindings.FirstOrDefault(b => b.ParameterName == name);
        var variable = binding is not null && variables.TryGetValue(binding.VariableKey, out var json) ? json : null;

        if (binding?.Mode == Fixed && variable is not null)
            return Convert(parameter, JsonDocument.Parse(variable).RootElement, $"the variable {binding.VariableKey}");
        if (arguments.TryGetValue(name, out var argument))
            return Convert(parameter, argument, "the value of the step");
        if (binding?.Mode == Preset && variable is not null)
            return Convert(parameter, JsonDocument.Parse(variable).RootElement, $"the variable {binding.VariableKey}");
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
