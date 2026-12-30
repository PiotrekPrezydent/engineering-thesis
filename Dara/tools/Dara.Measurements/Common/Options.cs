using System.Globalization;

namespace Dara.Measurements.Common;

// --name value and --flag of one command; a name the command does not know is refused, so a typo never starts a series
// with settings nobody asked for
public sealed class Options
{
    private readonly Dictionary<string, List<string>> _values = new(StringComparer.Ordinal);
    private readonly HashSet<string> _flags = new(StringComparer.Ordinal);

    public Options(IReadOnlyList<string> args, string[] names, string[] flags)
    {
        for (var i = 0; i < args.Count; i++)
        {
            var name = args[i];
            if (flags.Contains(name))
                _flags.Add(name);
            else if (!names.Contains(name))
                throw new Refusal($"unknown option {name}; known: {string.Join(", ", names.Concat(flags))}");
            else if (i + 1 == args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new Refusal($"{name} needs a value");
            else
            {
                if (!_values.TryGetValue(name, out var values))
                    _values[name] = values = [];
                values.Add(args[++i]);
            }
        }
    }

    public bool Has(string flag) => _flags.Contains(flag);

    public IReadOnlyList<string> All(string name) => _values.GetValueOrDefault(name) ?? [];

    public string? Find(string name)
    {
        var values = All(name);
        return values.Count > 1 ? throw new Refusal($"{name} is given {values.Count} times") : values.FirstOrDefault();
    }

    public string Get(string name) => Find(name) ?? throw new Refusal($"{name} is missing");

    public int? FindNumber(string name)
    {
        if (Find(name) is not { } text)
            return null;

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw new Refusal($"{name} is not a whole number: {text}");
    }

    // a list with commas, null when the option is not given
    public IReadOnlyList<string>? FindList(string name)
    {
        return Find(name)?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
