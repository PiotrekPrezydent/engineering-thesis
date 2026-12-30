using Dara.DevTools.Environment;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.Parts.WebPanel;

// the account panel Dara.Clients.Web, served by Dara.Api at / (the host refers to it for its static files only): no
// process of its own, because the profile of the panel alone has no routes of the api. It builds the panel when its
// build is missing; it is up when the host answers GET / with the page of the panel
public sealed class WebPanelPart : IPart
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(3) };

    public string Name => PartCatalog.WebPanel;
    public PartKind Kind => PartKind.Served;
    public IReadOnlyList<string> DependsOn => [];

    public IReadOnlyList<EnvRequirement> RequiredEnv(LaunchOptions options)
    {
        return [];
    }

    public Uri? Address(PartContext context)
    {
        return LaunchSettingsReader.HttpUrl(context.Paths.ApiProject);
    }

    public Task<PartLaunch?> PrepareAsync(PartContext context)
    {
        if (File.Exists(context.Paths.WebPanelBuild))
            return Task.FromResult<PartLaunch?>(PartLaunch.None);

        context.Say($"{Name}: no build of Dara.Clients.Web yet, building it");
        return Task.FromResult<PartLaunch?>(new PartLaunch("dotnet",
            ["build", context.Paths.WebPanelProject, "--nologo", "-v", "q", "-nodeReuse:false"], context.Paths.Root, LaunchMode.Background));
    }

    public async Task<HealthState> ProbeAsync(PartContext context, PartProcess? process, CancellationToken cancellationToken)
    {
        if (process is { IsRunning: true })
            return HealthState.Starting;

        try
        {
            using var response = await Http.GetAsync(Address(context), cancellationToken);
            return response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType == "text/html"
                ? HealthState.Healthy
                : HealthState.Unhealthy;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            // the api is not running
            return HealthState.Stopped;
        }
    }
}
