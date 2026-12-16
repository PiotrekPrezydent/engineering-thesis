namespace Dara.DevTools.Environment;

// the three .env files of a local run
public enum EnvFileId
{
    // Dara/.env: docker compose and the slots of the agent run tests
    Compose,
    // Dara/src/.env: Dara.Api and Dara.Storage.Api, read by Dara.MigrationService too
    Server,
    // Dara/tools/Dara.MigrationService/.env: the seed
    Migrations
}

// KEY=VALUE lines of one .env file the way the hosts read them (DotEnv of Dara.Api): blank lines and # comments are
// skipped, the first value of a key wins, an empty value counts as missing, and a variable of the process wins over the
// file. Values are only for the code that needs one; nothing here prints them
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
            : new EnvFile(name, false, new Dictionary<string, string>(), processWins: true);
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

        return _values.TryGetValue(key, out var value) && value.Length > 0 ? value : null;
    }

    public bool Has(string key)
    {
        return Get(key) is not null;
    }

    private static Dictionary<string, string> ParseLines(IEnumerable<string> lines)
    {
        var values = new Dictionary<string, string>();
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
                continue;

            var parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2)
                values.TryAdd(parts[0], parts[1]);
        }

        return values;
    }
}

// the three .env files, read once per command
public sealed record EnvFileSet(EnvFile Compose, EnvFile Server, EnvFile Migrations)
{
    public EnvFile this[EnvFileId id] => id switch
    {
        EnvFileId.Compose => Compose,
        EnvFileId.Server => Server,
        _ => Migrations
    };

    public IReadOnlyList<EnvFile> All => [Compose, Server, Migrations];

    public static EnvFileSet Read(DevPaths paths)
    {
        return new EnvFileSet(
            EnvFile.Read(paths.ComposeEnvFile, paths.Show(paths.ComposeEnvFile)),
            EnvFile.Read(paths.ServerEnvFile, paths.Show(paths.ServerEnvFile)),
            EnvFile.Read(paths.MigrationsEnvFile, paths.Show(paths.MigrationsEnvFile)));
    }
}
