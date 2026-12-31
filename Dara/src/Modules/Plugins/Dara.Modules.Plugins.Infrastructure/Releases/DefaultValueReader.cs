using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Dara.Modules.Plugins.Infrastructure.Releases;

// the default of a parameter as json, the same value MEAI writes
internal static class DefaultValueReader
{
    // [DefaultValue(x)] wins over the c# default like in MEAI; DefaultValue throws under metadata load context, so the
    // raw value is read; a parameter without a default is required
    public static (bool HasDefault, string? Json) Read(ParameterInfo parameter, IList<CustomAttributeData> attributes)
    {
        var defaultValue = attributes.Find("System.ComponentModel.DefaultValueAttribute");
        if (defaultValue is { ConstructorArguments.Count: 1 })
        {
            return (true, Json(defaultValue.ConstructorArguments[0].Value, parameter.ParameterType));
        }

        return parameter.HasDefaultValue ? (true, Json(parameter.RawDefaultValue, parameter.ParameterType)) : (false, null);
    }

    private static string Json(object? raw, Type type)
    {
        var isNullableValue = type.IsGenericType && type.GetGenericTypeDefinition().FullName == "System.Nullable`1";
        var underlying = isNullableValue ? type.GetGenericArguments()[0] : type;

        if (raw is null)
        {
            // "= default" of a struct is stored as a null constant, MEAI writes default(T)
            return !isNullableValue && type.IsValueType ? JsonSerializer.Serialize(DefaultOf(underlying)) : "null";
        }

        if (underlying.IsEnum)
        {
            // the constant is the underlying number, MEAI writes the name
            var field = underlying.GetFields(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(f => Equals(f.GetRawConstantValue(), raw));
            return field is null ? JsonSerializer.Serialize(raw) : JsonSerializer.Serialize(field.Name);
        }

        // json has no text for NaN and infinity: it goes on as it is and is refused together with its parameter
        var isFinite = raw switch
        {
            double number => double.IsFinite(number),
            float number => float.IsFinite(number),
            _ => true
        };
        return isFinite ? JsonSerializer.Serialize(raw) : Convert.ToString(raw, CultureInfo.InvariantCulture)!;
    }

    private static object DefaultOf(Type type)
    {
        return type.FullName switch
        {
            "System.DateTime" => default(DateTime),
            "System.DateTimeOffset" => default(DateTimeOffset),
            "System.DateOnly" => default(DateOnly),
            "System.TimeOnly" => default(TimeOnly),
            "System.Guid" => Guid.Empty,
            "System.Boolean" => false,
            "System.Char" => default(char),
            _ when type.IsEnum => type.GetEnumNames().FirstOrDefault() ?? "",
            _ => 0
        };
    }
}
