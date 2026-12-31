using Dara.DevTools.Environment;
using Dara.DevTools.Parts;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.UnitTests.Fakes;

// a part with a small real process: a service runs until it is stopped, anything else ends at once with its exit code
public sealed class FakePart(string name, PartKind kind, List<string> events, params string[] dependsOn) : IPart
{
    public string Name => name;
    public PartKind Kind => kind;
    public IReadOnlyList<string> DependsOn => dependsOn;
    public bool HoldsDatabase { get; init; }
    public int ExitCode { get; set; }

    public IReadOnlyList<EnvRequirement> RequiredEnv(LaunchOptions options)
    {
        return [];
    }

    public Task<PartLaunch?> PrepareAsync(PartContext context)
    {
        events.Add($"start {name}{(context.Options.Watch ? "" : " without watch")}");
        return Task.FromResult<PartLaunch?>(kind == PartKind.Service
            ? new PartLaunch("ping", ["-n", "300", "127.0.0.1"], context.Paths.Root, LaunchMode.Background)
            : new PartLaunch("exit", [ExitCode.ToString()], context.Paths.Root, LaunchMode.Background));
    }

    public Task<HealthState> ProbeAsync(PartContext context, PartProcess? process, CancellationToken cancellationToken)
    {
        return Task.FromResult(HealthStates.OfProcess(process));
    }

    public Task StopAsync(PartContext context, PartProcess? process)
    {
        events.Add($"stop {name}");
        return process?.StopAsync() ?? Task.CompletedTask;
    }
}
