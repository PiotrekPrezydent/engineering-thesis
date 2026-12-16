using Dara.DevTools.Environment;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.Parts.StorageApi;

// Dara.Storage.Api, the local file storage server the seed points the default server to: dotnet run with the profile
// http, on the address of that profile. Urls of its appsettings.json wins over applicationUrl, so the address goes in the
// variable Urls of its process. Ready when the port answers (a request without X-Api-Key gets 401)
public sealed class StorageApiPart : IPart
{
    public string Name => PartCatalog.StorageApi;
    public PartKind Kind => PartKind.Service;
    public IReadOnlyList<string> DependsOn => [PartCatalog.Migrations];

    public IReadOnlyList<EnvRequirement> RequiredEnv(LaunchOptions options)
    {
        return [new EnvRequirement(EnvFileId.Server, EnvKeys.StorageApiKey)];
    }

    public Uri? Address(PartContext context)
    {
        return LaunchSettingsReader.HttpUrl(context.Paths.StorageApiProject);
    }

    public Task<PartLaunch?> PrepareAsync(PartContext context)
    {
        var project = context.Paths.StorageApiProject;
        var launch = new PartLaunch("dotnet", ["run", "--project", project, "--launch-profile", LaunchSettingsReader.Profile], project,
            context.Options.Window ? LaunchMode.Window : LaunchMode.Background)
        {
            Environment = new Dictionary<string, string> { ["Urls"] = Address(context)!.GetLeftPart(UriPartial.Authority) }
        };
        return Task.FromResult<PartLaunch?>(launch);
    }

    public async Task<HealthState> ProbeAsync(PartContext context, PartProcess? process, CancellationToken cancellationToken)
    {
        if (await TcpPortProbe.IsOpenAsync(Address(context)!, cancellationToken))
            return HealthState.Healthy;

        return process is { IsRunning: true } ? HealthState.Starting : HealthState.Stopped;
    }
}
