using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Dara.DevTools.Interaction;

namespace Dara.DevTools.Plugins;

// asks for the value of each parameter with the choice its attributes allow: [AllowedValues], an enum and bool from a
// list, [Range] as a number in its range, anything else as text (json for other types); a default value is kept by
// Enter or marked in the list, a CancellationToken is not asked for
public sealed class ArgumentReader
{
    private readonly Prompt _prompt;

    public ArgumentReader(Prompt prompt)
    {
        _prompt = prompt;
    }

    // null when the user went back
    public object?[]? Read(MethodInfo method)
    {
        var parameters = method.GetParameters();
        var values = new object?[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
        {
            if (!TryRead(parameters[i], out values[i]))
                return null;
        }

        return values;
    }

    public bool TryRead(ParameterInfo parameter, out object? value)
    {
        value = null;
        if (parameter.ParameterType == typeof(CancellationToken))
        {
            value = CancellationToken.None;
            return true;
        }

        var type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;
        var description = parameter.GetCustomAttribute<DescriptionAttribute>()?.Description;
        var label = description is null ? parameter.Name! : $"{parameter.Name} - {description}";
        var defaultValue = parameter.HasDefaultValue ? parameter.DefaultValue : null;

        var allowed = parameter.GetCustomAttribute<AllowedValuesAttribute>()?.Values;
        IReadOnlyList<object?>? options = allowed is not null ? allowed.Select(v => Convert(v, type)).ToList()
            : type.IsEnum ? Enum.GetValues(type).Cast<object?>().ToList()
            : type == typeof(bool) ? [true, false]
            : null;
        if (options is not null)
        {
            var marked = (Func<object?, string>)(v => Equals(v, defaultValue) ? $"{Text(v)} (default)" : Text(v));
            return _prompt.TryChoose(label, options, marked, out value);
        }

        var range = parameter.GetCustomAttribute<RangeAttribute>();
        if (range is not null)
        {
            var min = System.Convert.ToDouble(range.Minimum, CultureInfo.InvariantCulture);
            var max = System.Convert.ToDouble(range.Maximum, CultureInfo.InvariantCulture);
            var fallback = defaultValue is null ? (double?)null : System.Convert.ToDouble(defaultValue, CultureInfo.InvariantCulture);
            if (!_prompt.TryNumber(label, min, max, fallback, out var number))
                return false;

            value = System.Convert.ChangeType(number, type, CultureInfo.InvariantCulture);
            return true;
        }

        while (true)
        {
            if (!_prompt.TryText(label, defaultValue is null ? null : Text(defaultValue), out var text))
                return false;

            try
            {
                value = Convert(text, type);
                return true;
            }
            catch (Exception e) when (e is FormatException or InvalidCastException or OverflowException or JsonException or ArgumentException)
            {
                _prompt.Say($"not a {type.Name}: {e.Message}");
            }
        }
    }

    // text and json to the type of the parameter; other values (of [AllowedValues]) are converted the same way
    public static object? Convert(object? value, Type type)
    {
        if (value is null || type.IsInstanceOfType(value))
            return value;

        var text = System.Convert.ToString(value, CultureInfo.InvariantCulture)!;
        if (type.IsEnum)
            return Enum.Parse(type, text, ignoreCase: true);

        if (typeof(IConvertible).IsAssignableFrom(type))
            return System.Convert.ChangeType(text, type, CultureInfo.InvariantCulture);

        return JsonSerializer.Deserialize(text, type, FunctionCall.Json);
    }

    private static string Text(object? value)
    {
        return System.Convert.ToString(value, CultureInfo.InvariantCulture) ?? "null";
    }
}
