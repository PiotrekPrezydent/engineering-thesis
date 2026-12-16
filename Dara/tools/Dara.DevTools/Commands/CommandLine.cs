namespace Dara.DevTools.Commands;

// the arguments of one command: its name, the positional arguments (parts, stacks, a plugin) and the switches, --flag,
// --key value or --key=value. The menu runs a command without arguments and with Interactive set, so it asks for what
// is missing
public sealed class CommandLine
{
    // the switches that take a value
    public static readonly IReadOnlySet<string> Valued = new HashSet<string>
    {
        "--seed", "--timeout", "--lines", "--grep", "--account", "--name", "--plugin"
    };

    private readonly Dictionary<string, string?> _switches;

    private CommandLine(string name, IReadOnlyList<string> positional, Dictionary<string, string?> switches, bool interactive)
    {
        Name = name;
        Positional = positional;
        _switches = switches;
        Interactive = interactive;
    }

    public string Name { get; }
    public IReadOnlyList<string> Positional { get; }
    public bool Interactive { get; }
    public IReadOnlyCollection<string> Switches => _switches.Keys;

    public static CommandLine ForMenu(string name)
    {
        return new CommandLine(name, [], new Dictionary<string, string?>(), interactive: true);
    }

    // ArgumentException for a switch without its value
    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        var positional = new List<string>();
        var switches = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < args.Count; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                positional.Add(arg);
                continue;
            }

            var equals = arg.IndexOf('=');
            if (equals > 0)
            {
                switches[arg[..equals]] = arg[(equals + 1)..];
                continue;
            }

            if (Valued.Contains(arg))
            {
                if (i + 1 >= args.Count)
                    throw new ArgumentException($"{arg} needs a value");
                switches[arg] = args[++i];
                continue;
            }

            switches[arg] = null;
        }

        return new CommandLine(args[0], positional, switches, interactive: false);
    }

    public bool Has(string key)
    {
        return _switches.ContainsKey(key);
    }

    public string? Value(string key)
    {
        return _switches.GetValueOrDefault(key);
    }

    // ArgumentException for a value that is not a positive number
    public int Number(string key, int defaultValue)
    {
        if (Value(key) is not { } text)
            return defaultValue;

        return int.TryParse(text, out var number) && number > 0 ? number : throw new ArgumentException($"{key} needs a positive number");
    }
}
