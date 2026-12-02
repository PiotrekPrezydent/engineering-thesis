using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Dara.Modules.Plugins.Domain.Types;
using static Dara.Modules.Plugins.Infrastructure.Releases.CustomAttributeDataExtensions;

namespace Dara.Modules.Plugins.Infrastructure.Releases;

// maps a c# type and its DataAnnotations to the type model the same way MEAI writes json schema; only simple types,
// lists and objects are rejected for now
internal static class ParameterTypeReader
{
    // null with a problem when the server cannot map the type
    public static TypeDescription? Read(Type type, Assembly plugin, Func<byte> nullableByte, IList<CustomAttributeData> attributes,
        string where, List<string> problems)
    {
        if (type.IsGenericParameter)
        {
            problems.Add($"{where}: generic parameter {type.Name} is not supported");
            return null;
        }

        var isNullable = false;
        if (type.IsGenericType && type.GetGenericTypeDefinition().FullName == "System.Nullable`1")
        {
            isNullable = true;
            type = type.GetGenericArguments()[0];
        }
        else if (!type.IsValueType)
        {
            // an oblivious reference is not nullable, like in MEAI
            isNullable = nullableByte() == 2;
        }

        var mapped = Map(type, plugin, where, problems);
        if (mapped is null)
        {
            return null;
        }

        var problemsBefore = problems.Count;
        var constrained = attributes.Aggregate(mapped with { IsNullable = isNullable }, (current, attribute) => Constrain(current, attribute, where, problems));

        return problems.Count == problemsBefore ? constrained : null;
    }

    private static TypeDescription? Map(Type type, Assembly plugin, string where, List<string> problems)
    {
        if (type.IsEnum)
        {
            if (type.GetCustomAttributesData().Has("System.FlagsAttribute"))
            {
                problems.Add($"{where}: [Flags] enum {type.Name} is not supported");
                return null;
            }

            // names sorted by value, like MEAI
            return new StringType { Enum = type.GetEnumNames() };
        }

        TypeDescription? mapped = type.Assembly == plugin ? null : type.FullName switch
        {
            "System.String" => new StringType(),
            "System.Char" => new StringType { MinLength = 1, MaxLength = 1 },
            "System.Guid" => new StringType { Format = "uuid" },
            "System.DateTime" or "System.DateTimeOffset" => new StringType { Format = "date-time" },
            "System.DateOnly" => new StringType { Format = "date" },
            "System.TimeOnly" => new StringType { Format = "time" },
            "System.Uri" => new StringType { Format = "uri" },
            "System.Int32" or "System.Int64" or "System.Int16" or "System.Byte" => new IntegerType(),
            "System.Single" or "System.Double" or "System.Decimal" => new NumberType(),
            "System.Boolean" => new BooleanType(),
            _ => null
        };

        if (mapped is null)
        {
            problems.Add($"{where}: type {type.FullName} is not supported, only text, numbers, booleans, dates, guids, uris and enums are");
        }

        return mapped;
    }

    // one DataAnnotations attribute; other attributes change nothing
    private static TypeDescription Constrain(TypeDescription type, CustomAttributeData attribute, string where, List<string> problems)
    {
        var fullName = attribute.AttributeType.FullName ?? "";
        if (!fullName.StartsWith(DataAnnotations, StringComparison.Ordinal))
        {
            return type;
        }

        var name = fullName[DataAnnotations.Length..];
        var arguments = attribute.ConstructorArguments;

        switch (name, type)
        {
            case ("RangeAttribute", IntegerType or NumberType):
                return Range(type, attribute, where, problems);
            case ("StringLengthAttribute", StringType s):
                return s with { MaxLength = (int)arguments[0].Value!, MinLength = attribute.Named("MinimumLength") is int min and > 0 ? min : s.MinLength };
            case ("MinLengthAttribute", StringType s):
                return s with { MinLength = (int)arguments[0].Value! };
            case ("MaxLengthAttribute", StringType s):
                return arguments.Count == 1 ? s with { MaxLength = (int)arguments[0].Value! } : s;
            case ("LengthAttribute", StringType s):
                return s with { MinLength = (int)arguments[0].Value!, MaxLength = (int)arguments[1].Value! };
            case ("RegularExpressionAttribute", StringType s):
                return Pattern(s, (string)arguments[0].Value!, where, problems);
            case ("AllowedValuesAttribute", StringType s):
                return AllowedValues(s, arguments, where, problems);
            case ("EmailAddressAttribute", StringType s):
                return s with { Format = "email" };
            case ("UrlAttribute", StringType s):
                return s with { Format = "uri" };
            case ("RangeAttribute" or "StringLengthAttribute" or "MinLengthAttribute" or "MaxLengthAttribute" or "LengthAttribute"
                or "RegularExpressionAttribute" or "AllowedValuesAttribute" or "EmailAddressAttribute" or "UrlAttribute", _):
                problems.Add($"{where}: [{name[..^"Attribute".Length]}] does not fit this type");
                return type;
            default:
                return type;
        }
    }

    // exclusive limits of an integer move by one, a number keeps them inclusive because the model has no exclusive limit
    private static TypeDescription Range(TypeDescription type, CustomAttributeData attribute, string where, List<string> problems)
    {
        var arguments = attribute.ConstructorArguments;
        var textLimits = arguments[0].ArgumentType.FullName == "System.Type";
        var minimum = textLimits ? ParseLimit(arguments[1].Value) : ToDecimal(arguments[0].Value);
        var maximum = textLimits ? ParseLimit(arguments[2].Value) : ToDecimal(arguments[1].Value);

        if (textLimits && (minimum is null || maximum is null))
        {
            problems.Add($"{where}: [Range] limits must be numbers");
            return type;
        }

        if (type is NumberType number)
        {
            return number with { Minimum = minimum, Maximum = maximum };
        }

        var exclusiveMinimum = attribute.Named("MinimumIsExclusive") is true;
        var exclusiveMaximum = attribute.Named("MaximumIsExclusive") is true;
        var integer = (IntegerType)type;
        return integer with
        {
            Minimum = minimum is { } min ? ToLong(exclusiveMinimum && decimal.Truncate(min) == min ? min + 1 : Math.Ceiling(min)) : null,
            Maximum = maximum is { } max ? ToLong(exclusiveMaximum && decimal.Truncate(max) == max ? max - 1 : Math.Floor(max)) : null
        };
    }

    private static StringType Pattern(StringType type, string pattern, string where, List<string> problems)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.None, StringType.PatternTimeout);
            return type with { Pattern = pattern };
        }
        catch (ArgumentException)
        {
            problems.Add($"{where}: [RegularExpression] {pattern} is not a valid regular expression");
            return type;
        }
    }

    // a c# enum and [AllowedValues] together allow the values in both
    private static StringType AllowedValues(StringType type, IList<CustomAttributeTypedArgument> arguments, string where, List<string> problems)
    {
        var items = ((ReadOnlyCollection<CustomAttributeTypedArgument>)arguments[0].Value!).Select(i => i.Value).ToList();
        if (items.Any(i => i is not (string or null)))
        {
            problems.Add($"{where}: [AllowedValues] must list text values");
            return type;
        }

        var allowed = items.OfType<string>().ToList();
        return type with { Enum = type.Enum is null ? allowed : type.Enum.Where(allowed.Contains).ToList() };
    }

    private static decimal? ToDecimal(object? value)
    {
        try
        {
            return value switch
            {
                int i => i,
                long l => l,
                double d when double.IsFinite(d) => (decimal)d,
                _ => null
            };
        }
        catch (OverflowException)
        {
            // int.MaxValue as a double limit or wider, the same as no limit
            return null;
        }
    }

    private static decimal? ParseLimit(object? value)
    {
        return value is string text && decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var limit) ? limit : null;
    }

    private static long? ToLong(decimal value)
    {
        return value is >= long.MinValue and <= long.MaxValue ? (long)value : null;
    }
}
