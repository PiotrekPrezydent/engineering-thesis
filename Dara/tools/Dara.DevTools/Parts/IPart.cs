using Dara.DevTools.Environment;
using Dara.DevTools.Runtime;
using Dara.DevTools.Runtime.Readiness;

namespace Dara.DevTools.Parts;

// one part of a local run: what it is, what it needs, how it starts, shows its state and stops. PrepareAsync builds
// the launch from scratch on every start, a restart too
public interface IPart
{
    string Name { get; }
    PartKind Kind { get; }
    IReadOnlyList<string> DependsOn { get; }

    // it keeps connections to the databases open, so it stops before the migrations and starts after them
    bool HoldsDatabase => false;

    // the keys it needs (or may use) in the .env files with these options
    IReadOnlyList<EnvRequirement> RequiredEnv(LaunchOptions options);

    // the address it listens on, checked for a free port before the start and shown by status; null without one
    Uri? Address(PartContext context) => null;

    // what to run, PartLaunch.None when it is up without a process of its own, null when it cannot start now (it has
    // said why)
    Task<PartLaunch?> PrepareAsync(PartContext context);

    // the state now; process is its running process when the tool knows one
    Task<HealthState> ProbeAsync(PartContext context, PartProcess? process, CancellationToken cancellationToken);

    // the default closes the whole tree of its process
    Task StopAsync(PartContext context, PartProcess? process)
    {
        return process?.StopAsync() ?? Task.CompletedTask;
    }

    // once after its process ended, however it ended
    void CleanUp(PartContext context)
    {
    }
}
