using Dara.DevTools.Environment;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.Parts.SqlServer;

// SQL Server 2022 in Docker from Dara/docker-compose.yml: compose reads MSSQL_SA_PASSWORD from Dara/.env of its folder
// and returns once the healthcheck passes (--wait); stop keeps the data in the volume. The compose file has the port
public sealed class SqlServerPart : IPart
{
    public const int Port = 1433;

    private const string Service = "sqlserver";

    public string Name => PartCatalog.SqlServer;
    public PartKind Kind => PartKind.Container;
    public IReadOnlyList<string> DependsOn => [];

    public IReadOnlyList<EnvRequirement> RequiredEnv(LaunchOptions options)
    {
        return [new EnvRequirement(EnvFileId.Compose, EnvKeys.SaPassword)];
    }

    public Task<PartLaunch?> PrepareAsync(PartContext context)
    {
        return Task.FromResult<PartLaunch?>(new PartLaunch("docker", [.. Compose(context), "up", "-d", "--wait"], context.Paths.Root, LaunchMode.Background));
    }

    public async Task<HealthState> ProbeAsync(PartContext context, PartProcess? process, CancellationToken cancellationToken)
    {
        if (process is { IsRunning: true })
            return HealthState.Starting;

        var (exitCode, output) = await context.Shell.CaptureAsync("docker", [.. Compose(context), "ps", "--status", "running", "--quiet", Service]);
        return exitCode != 0 ? HealthState.Unknown
            : output.Trim().Length > 0 ? HealthState.Healthy
            : HealthState.Stopped;
    }

    public async Task StopAsync(PartContext context, PartProcess? process)
    {
        if (process is not null)
            await process.StopAsync();

        await context.Shell.RunAsync("docker", [.. Compose(context), "stop"]);
    }

    private static string[] Compose(PartContext context)
    {
        return ["compose", "--project-directory", context.Paths.Root, "-f", context.Paths.ComposeFile];
    }
}
