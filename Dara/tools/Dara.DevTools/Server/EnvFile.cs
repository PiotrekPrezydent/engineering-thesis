namespace Dara.DevTools.Server;

// KEY=VALUE lines of a .env file the way the api reads them (Dara.Api DotEnv): blank lines and # comments are skipped,
// the first value of a key wins
public static class EnvFile
{
    // null when there is no file
    public static IReadOnlyDictionary<string, string>? Read(string path)
    {
        return File.Exists(path) ? Parse(File.ReadAllLines(path)) : null;
    }

    public static IReadOnlyDictionary<string, string> Parse(IEnumerable<string> lines)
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
