namespace Dara.DevTools.Environment;

// KEY=VALUE lines of one .env file the way the hosts read them (DotEnv of Dara.Api): blank lines and # comments are
// skipped, the case of a key does not matter, its last value that is not empty wins, and a variable of the process wins
// over the file. Values are only for the code that needs one; nothing here prints them
public sealed class EnvFile
{
    private readonly IReadOnlyDictionary<string, string> _values;
    private readonly bool _processWins;

    private EnvFile(string name, bool exists, IReadOnlyDictionary<string, string> values, bool processWins)
    {
        Name = name;
        Exists = exists;
        _values = values;
        _processWins = processWins;
    }

    // the path for messages, Dara/src/.env
    public string Name { get; }
    public bool Exists { get; }
    public IReadOnlyCollection<string> Keys => _values.Keys.ToList();

    // a missing file has no keys, the variables of the process still count
    public static EnvFile Read(string path, string name)
    {
        return File.Exists(path)
            ? new EnvFile(name, true, ParseLines(File.ReadAllLines(path)), processWins: true)
            : new EnvFile(name, false, ParseLines([]), processWins: true);
    }

    // the lines only, without the variables of the process
    public static EnvFile Parse(IEnumerable<string> lines, string name = ".env")
    {
        return new EnvFile(name, true, ParseLines(lines), processWins: false);
    }

    // null when the key is missing or empty
    public string? Get(string key)
    {
        var fromProcess = _processWins ? System.Environment.GetEnvironmentVariable(key) : null;
        if (!string.IsNullOrEmpty(fromProcess))
            return fromProcess;

        return _values.TryGetValue(key, out var value) ? value : null;
    }

    public bool Has(string key)
    {
        return Get(key) is not null;
    }

    private static Dictionary<string, string> ParseLines(IEnumerable<string> lines)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
                continue;

            var parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2 && parts[0].Length > 0 && parts[1].Length > 0)
                values[parts[0]] = parts[1];
        }

        return values;
    }
}
