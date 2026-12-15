using Dara.Api.Configuration;

namespace Dara.Modules.Groups.AgentRunTests.Providers;

// the three slots of model providers, read at run time from Dara/.env (the folder of Dara.slnx above the test) and from the
// variables of the process, which win; prints nothing, an empty value counts as missing
public static class ProviderSlots
{
    public const int Count = 3;

    private const string SolutionFile = "Dara.slnx";

    private static readonly Lazy<IConfiguration> Configuration = new(Read);

    public static ProviderSlot Get(int number)
    {
        if (number is < 1 or > Count)
            throw new ArgumentOutOfRangeException(nameof(number), number, $"slots are numbered 1 to {Count}");

        var section = Configuration.Value.GetSection($"AgentTests:Provider{number}");
        var endpoint = Value(section["Endpoint"]);

        return new ProviderSlot(number, Value(section["Name"]), Value(section["ApiKey"]), Value(section["Model"]),
            endpoint is null ? null : new Uri(endpoint));
    }

    private static IConfiguration Read()
    {
        var builder = new ConfigurationBuilder();
        var folder = FindSolutionFolder();
        if (folder is not null)
            builder.AddInMemoryCollection(DotEnv.Read(Path.Combine(folder, ".env")));

        return builder.AddEnvironmentVariables().Build();
    }

    private static string? FindSolutionFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, SolutionFile)))
                return folder.FullName;
        }

        return null;
    }

    private static string? Value(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
