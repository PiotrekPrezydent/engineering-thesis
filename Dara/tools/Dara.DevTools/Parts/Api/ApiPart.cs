using Dara.DevTools.Clients;
using Dara.DevTools.Environment;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.Parts.Api;

// Dara.Api with the panel: dotnet watch (a change hot reloads, a change hot reload cannot apply restarts the app by
// itself; --no-watch: dotnet run) with the profile http, so the address is the one of its launchSettings.json. The
// variables of dotnet watch go to its own process. Ready when /health answers Healthy or Degraded
public sealed class ApiPart : IPart
{
    public string Name => PartCatalog.Api;
    public PartKind Kind => PartKind.Service;
    public IReadOnlyList<string> DependsOn => [PartCatalog.Migrations, PartCatalog.WebPanel];
    public bool HoldsDatabase => true;

    public IReadOnlyList<EnvRequirement> RequiredEnv(LaunchOptions options)
    {
        return
        [
            new EnvRequirement(EnvFileId.Server, EnvKeys.JwtSigningKey),
            new EnvRequirement(EnvFileId.Server, EnvKeys.ConnectionString),
            new EnvRequirement(EnvFileId.Server, EnvKeys.ApiKeyProtectionKey)
        ];
    }

    public Uri? Address(PartContext context)
    {
        return LaunchSettingsReader.HttpUrl(context.Paths.ApiProject);
    }

    public Task<PartLaunch?> PrepareAsync(PartContext context)
    {
        var project = context.Paths.ApiProject;
        var mode = context.Options.Window ? LaunchMode.Window : LaunchMode.Background;
        var launch = context.Options.Watch
            ? new PartLaunch("dotnet", ["watch", "--non-interactive", "run", "--project", project, "--launch-profile", LaunchSettingsReader.Profile], project, mode)
            {
                Environment = new Dictionary<string, string>
                {
                    ["DOTNET_WATCH_RESTART_ON_RUDE_EDIT"] = "true",
                    ["DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER"] = "1"
                }
            }
            : new PartLaunch("dotnet", ["run", "--project", project, "--launch-profile", LaunchSettingsReader.Profile], project, mode);

        context.Say($"{Name}: panel at {Address(context)} (accounts of the seed dev: {string.Join(", ", SeedAccounts.All)}, " +
            $"password {EnvKeys.AccountsPassword} of {context.Env.Migrations.Name})");
        return Task.FromResult<PartLaunch?>(launch);
    }

    public async Task<HealthState> ProbeAsync(PartContext context, PartProcess? process, CancellationToken cancellationToken)
    {
        var state = await HttpHealthProbe.ProbeAsync(Address(context)!, cancellationToken);
        if (state != HealthState.Unknown)
            return state;

        return process is { IsRunning: true } ? HealthState.Starting : HealthState.Stopped;
    }
}
