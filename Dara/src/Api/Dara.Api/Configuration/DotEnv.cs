using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Memory;

namespace Dara.Api.Configuration;

// KEY=VALUE lines of a .env file as a source of the configuration, Section__Key becomes Section:Key. The file
// overrides appsettings.json; a variable of the process and the command line still win over it. A missing file and
// an empty value are ignored
public static class DotEnv
{
    public static IConfigurationBuilder AddDotEnv(this IConfigurationBuilder configuration, string filePath)
    {
        var values = Read(filePath);
        if (values.Count == 0)
            return configuration;

        var source = new MemoryConfigurationSource { InitialData = values };

        // right before the environment variables without a prefix, which the default builder adds after appsettings
        var index = configuration.Sources.ToList().FindLastIndex(s => s is EnvironmentVariablesConfigurationSource { Prefix: null or "" });
        if (index < 0)
            configuration.Sources.Add(source);
        else
            configuration.Sources.Insert(index, source);

        return configuration;
    }

    public static Dictionary<string, string?> Read(string filePath)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(filePath))
            return values;

        foreach (var line in File.ReadAllLines(filePath))
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
                continue;

            var parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0)
                continue;

            values[parts[0].Replace("__", ConfigurationPath.KeyDelimiter)] = parts[1];
        }

        return values;
    }
}
