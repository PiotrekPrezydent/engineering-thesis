namespace Dara.DevTools.Environment;

// the folders and files of the Dara solution the tool works with: the projects of the parts, the three .env files, the
// builds in artifacts/ and the state and the logs of the tool in .data/devtools/. No ports here: LaunchSettingsReader
// reads them from the projects
public sealed record DevPaths(string Root)
{
    public const string SolutionFile = "Dara.slnx";

    // the three .env files of a local run, each next to its template .env.example; setup-dev.ps1 is their one writer
    public string ComposeEnvFile => Path.Combine(Root, ".env");
    public string ServerEnvFile => Path.Combine(Root, "src", ".env");
    public string MigrationsEnvFile => Path.Combine(MigrationServiceProject, ".env");
    public string SetupScript => Path.Combine(Root, "scripts", "setup-dev.ps1");

    // SQL Server in Docker, read by docker compose from this folder
    public string ComposeFile => Path.Combine(Root, "docker-compose.yml");

    public string ApiProject => Path.Combine(Root, "src", "Api", "Dara.Api");
    public string StorageApiProject => Path.Combine(Root, "src", "Api", "Dara.Storage.Api");
    public string WebPanelProject => Path.Combine(Root, "src", "Clients", "Dara.Clients.Web");
    public string ClientProject => Path.Combine(Root, "src", "Clients", "Dara.Clients.Cli");
    public string MigrationServiceProject => Path.Combine(Root, "tools", "Dara.MigrationService");
    public string AgentRunTestsProject => Path.Combine(Root, "tests", "Modules", "Groups", "Dara.Modules.Groups.AgentRunTests");
    public string PluginSources => Path.Combine(Root, "plugins");

    // what the tool runs from the builds (it never builds into them by a reference of its own)
    public string Artifacts => Path.Combine(Root, "artifacts");
    public string ClientExe => Path.Combine(Artifacts, "Clients", "Dara.Clients.Cli", "Debug", "net10.0", "Dara.Clients.Cli.exe");
    public string WebPanelBuild => Path.Combine(Artifacts, "Clients", "Dara.Clients.Web", "Debug", "net10.0", "Dara.Clients.Web.dll");
    public string PluginBuilds => Path.Combine(Artifacts, "plugins");

    // the state of the parts and their logs, git-ignored with .data/
    public string DataFolder => Path.Combine(Root, ".data", "devtools");
    public string StateFile => Path.Combine(DataFolder, "state.json");
    public string LogsFolder => Path.Combine(DataFolder, "logs");

    // a path for messages: Dara/... from the folder of the solution
    public string Show(string path)
    {
        return "Dara/" + Path.GetRelativePath(Root, path).Replace('\\', '/');
    }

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
