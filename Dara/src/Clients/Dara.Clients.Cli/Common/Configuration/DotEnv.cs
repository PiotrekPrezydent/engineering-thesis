namespace Dara.Clients.Cli.Common.Configuration;

// loads KEY=VALUE lines of a .env file into process environment variables, missing file is ignored; a variable
// already set in the process wins over the file
public static class DotEnv
{
    public static void Load(string filePath)
    {
        if (!File.Exists(filePath))
            return;

        foreach (var line in File.ReadAllLines(filePath))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                continue;

            var parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2)
                continue;

            if (Environment.GetEnvironmentVariable(parts[0]) is null)
                Environment.SetEnvironmentVariable(parts[0], parts[1]);
        }
    }
}
