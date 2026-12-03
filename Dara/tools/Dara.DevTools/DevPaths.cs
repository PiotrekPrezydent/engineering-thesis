namespace Dara.DevTools;

// the folders and files of the Dara solution the tool works with; everything it runs is already built in artifacts/
public sealed record DevPaths(string Root)
{
    public const string SolutionFile = "Dara.slnx";
    public const int ServerPort = 5273;
    public static readonly Uri ServerUrl = new($"http://localhost:{ServerPort}");

    public string ApiProject => Path.Combine(Root, "src", "Api", "Dara.Api");
    public string EnvFile => Path.Combine(ApiProject, ".env");
    public string SetupScript => Path.Combine(Root, "scripts", "setup-dev.ps1");

    // the folder start-server gives to the api with --seed (accounts bob and room-101), like run-api.ps1
    public string DefaultSeedFolder => Path.Combine(Root, "seeds", "default");
    public string ClientProject => Path.Combine(Root, "src", "Clients", "Dara.Clients.Cli");
    public string ClientExe => Path.Combine(Root, "artifacts", "Clients", "Dara.Clients.Cli", "Debug", "net10.0", "Dara.Clients.Cli.exe");
    public string PluginBuilds => Path.Combine(Root, "artifacts", "plugins");

    // the first folder with Dara.slnx from the given one up (the tool runs from artifacts/tools/ or from the sources)
    public static DevPaths? Find(string start)
    {
        for (var folder = new DirectoryInfo(start); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, SolutionFile)))
                return new DevPaths(folder.FullName);
        }

        return null;
    }
}
